namespace Hexalith.Projects.Integration.Tests;

using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Xunit;
using Xunit.Sdk;

/// <summary>Distinguishes owner admission failures from complete responses with incorrect paging.</summary>
public sealed class SupportedProjectReplayPagingTests
{
    /// <summary>A Folder dependency refusal fails at the relevant page without diagnosing a gap or retrying.</summary>
    [Theory]
    [InlineData(false, "first", EvidenceFreshnessState.Unavailable)]
    [InlineData(true, "second", EvidenceFreshnessState.Unavailable)]
    [InlineData(true, "second", EvidenceFreshnessState.Stale)]
    public async Task FolderVisibilityFailureDoesNotReportPagingLoss(bool secondPage, string ordinal, EvidenceFreshnessState freshness)
    {
        ProjectListPage unavailable = new([], null, false, new(AdmissionResponseState.Unavailable, DateTimeOffset.UnixEpoch, 0,
            [new("FolderVisibility", false, freshness, "FolderUnavailable")], []));
        string message = await ObserveFaultAsync(unavailable, secondPage).ConfigureAwait(true);
        Assert.Contains($"Fresh replay {ordinal} page could not establish paging truth: Folder owner visibility was not current (FolderUnavailable)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("duplicated or omitted", message, StringComparison.Ordinal);
    }

    /// <summary>An unavailable result with another component does not disclose its values or name Folder as the cause.</summary>
    [Fact]
    public async Task OtherAdmissionFailureReportsOnlyTheSafeCategory()
    {
        ProjectListPage unavailable = new([], null, false, new(AdmissionResponseState.Unavailable, DateTimeOffset.UnixEpoch, 0,
            [new("opaque-component", false, EvidenceFreshnessState.Unavailable, "private-reason-marker")], []));
        string message = await ObserveFaultAsync(unavailable, true).ConfigureAwait(true);
        Assert.Contains("supported read admission was not Complete", message, StringComparison.Ordinal);
        Assert.DoesNotContain("FolderUnavailable", message, StringComparison.Ordinal);
        Assert.DoesNotContain("opaque-component", message, StringComparison.Ordinal);
        Assert.DoesNotContain("private-reason-marker", message, StringComparison.Ordinal);
    }

    /// <summary>A Complete page with incorrect membership remains a paging failure.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteSecondPageWithADuplicateOrGapStillFailsPaging(bool duplicate)
    {
        ProjectListPage invalid = FirstPage() with { Items = duplicate ? FirstPage().Items : [], Cursor = null, HasMore = false };
        string message = await ObserveFaultAsync(invalid, true).ConfigureAwait(true);
        Assert.Contains("Fresh replay paging duplicated or omitted a Project.", message, StringComparison.Ordinal);
        Assert.DoesNotContain("FolderUnavailable", message, StringComparison.Ordinal);
    }

    /// <summary>A final Complete page with the right membership and an extra cursor fails continuation, not membership.</summary>
    [Fact]
    public async Task CompleteSecondPageWithAnExtraCursorFailsContinuation()
    {
        ProjectListPage first = FirstPage();
        ProjectListPage invalid = first with { Items = [first.Items[0] with { ProjectId = "project-b" }], HasMore = false };
        string message = await ObserveFaultAsync(invalid, true).ConfigureAwait(true);
        Assert.Contains("The final Complete replay page returned an unexpected continuation.", message, StringComparison.Ordinal);
        Assert.DoesNotContain("duplicated or omitted", message, StringComparison.Ordinal);
    }

    private static async Task<string> ObserveFaultAsync(ProjectListPage fault, bool secondPage)
    {
        int listCalls = 0;
        int openCalls = 0;
        TrueException exception = await Assert.ThrowsAsync<TrueException>(() => SupportedProjectReplayReadTruth.ObserveBothTenantTruthAsync(
            ["private-primary-tenant", "private-foreign-tenant"],
            (_, input) =>
            {
                listCalls++;
                return Task.FromResult(secondPage && input.Cursor is null ? FirstPage() : fault);
            },
            (_, _) =>
            {
                openCalls++;
                throw new InvalidOperationException("No open should run after the paging assertion fails.");
            })).ConfigureAwait(true);
        Assert.Equal(secondPage ? 2 : 1, listCalls);
        Assert.Equal(0, openCalls);
        Assert.DoesNotContain("private-primary-tenant", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private-cursor-marker", exception.Message, StringComparison.Ordinal);
        return exception.Message;
    }

    private static ProjectListPage FirstPage()
    {
        AdmissionSnapshot current = new(AdmissionResponseState.Complete, DateTimeOffset.UnixEpoch, 1, [], []);
        return new([new("project-a", null, ProjectLifecycle.Active, ReferenceState.Included, current)], "private-cursor-marker", true, current);
    }
}
