namespace Hexalith.Projects.Server.Tests.Queries;

using System.Globalization;
using System.Net;
using System.Text.Json;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Queries;
using Hexalith.Projects.Testing.Reads;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>Observes the supported receiver without changing the historical Story 6.7 matrix.</summary>
internal static class AdvisoryDiscoveryLimitComparison
{
    public const string Tenant = "tenant-a";
    public const string Actor = "actor-1";

    public static string ProjectId(int index) => "p" + index.ToString("D3", CultureInfo.InvariantCulture);

    public static async Task<(HttpStatusCode Status, JsonElement Body)> ObserveSupportedAsync(
        int population, string? conversationId = null)
    {
        var fixture = await SupportedProjectReadFixture.CreateAsync().ConfigureAwait(true);
        for (int i = 0; i < population; i++)
        {
            await fixture.SeedAsync(ProjectId(i), 100 + (i * 2)).ConfigureAwait(true);
        }

        string target = ProjectId(population - 1);
        var owner = new AdvisoryTestConversationDirectory
        {
            OnRead = _ => AdvisoryTestConversationDirectory.Result(
                new(new(conversationId!, null, "Project " + target, "Open"), false)),
        };
        var store = new AdvisoryGuardedReadStore(fixture.Store);
        var executor = new ProjectAdvisoryQueryExecutor(store, fixture.Gate, fixture.Binding,
            fixture.Folders, owner, fixture.Clock);
        QueryEnvelope query = conversationId is null
            ? fixture.Query(new ResolveProjectFromAttachmentsQuery([new("folder", "folder-" + target)]))
                with { QueryType = ResolveProjectFromAttachmentsQuery.QueryType }
            : fixture.Query(new ResolveProjectFromConversationQuery(conversationId))
                with { QueryType = ResolveProjectFromConversationQuery.QueryType };
        QueryResult result = conversationId is null
            ? await executor.FromAttachmentsAsync(query, TestContext.Current.CancellationToken).ConfigureAwait(true)
            : await executor.FromConversationAsync(query, TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.Success.ShouldBeTrue(result.ErrorMessage);
        store.Writes.ShouldBeEmpty();
        store.Reads.Distinct(StringComparer.Ordinal).Where(key => key != ProjectReadModelKeys.Index(Tenant))
            .Order(StringComparer.Ordinal)
            .ShouldBe(Enumerable.Range(0, Math.Min(population, 200))
                .Select(index => ProjectReadModelKeys.Detail(Tenant, ProjectId(index))));
        using ServiceProvider services = new ServiceCollection().AddLogging().BuildServiceProvider();
        using MemoryStream responseBody = new();
        DefaultHttpContext http = new() { RequestServices = services };
        http.Response.Body = responseBody;
        IResult response = new ProjectsQueryResponsePolicy().CreateResponse(query, result);
        await response.ExecuteAsync(http).ConfigureAwait(true);
        QueryResult wire = JsonSerializer.Deserialize<QueryResult>(responseBody.ToArray(), SupportedProjectReadFixture.Json)
            .ShouldNotBeNull();
        wire.Success.ShouldBeTrue();
        wire.ErrorMessage.ShouldBeNull();
        return ((HttpStatusCode)http.Response.StatusCode, wire.GetPayload());
    }

    public static void AssertNoParityCredit(string operation, HttpStatusCode retainedStatus, JsonElement retained,
        HttpStatusCode supportedStatus, JsonElement supported)
    {
        // A sharp discovery bound with healthy dependencies is not the approved degraded-advisory
        // cause. No caller assertion can turn this explicit unapproved cause into a D2 mapping.
        ReadCutoverComparator.IsApprovedUnavailablePair(operation, "advisory-discovery-limit",
            (int)retainedStatus, retained, (int)supportedStatus, supported,
            independentAuthorityAndNondisclosure: true, completeSupportedAssertions: true).ShouldBeFalse();
        supported.GetProperty("incomplete").GetBoolean().ShouldBeTrue();
        supported.GetProperty("result").ValueKind.ShouldBe(JsonValueKind.Null);
        supported.GetProperty("candidates").GetArrayLength().ShouldBe(0);
        supported.GetProperty("unsupportedInputKinds").GetArrayLength().ShouldBe(0);
    }

    public static void AssertCompleteSameCandidate(JsonElement retained, JsonElement supported, string projectId)
    {
        retained.GetProperty("result").GetString().ShouldBe("SingleCandidate");
        supported.GetProperty("result").GetString().ShouldBe("SingleCandidate");
        supported.GetProperty("incomplete").GetBoolean().ShouldBeFalse();
        JsonElement oldCandidate = retained.GetProperty("candidates").EnumerateArray().ShouldHaveSingleItem();
        JsonElement currentCandidate = supported.GetProperty("candidates").EnumerateArray().ShouldHaveSingleItem();
        oldCandidate.GetProperty("projectId").GetString().ShouldBe(projectId);
        currentCandidate.GetProperty("projectId").GetString().ShouldBe(projectId);
        foreach (string field in new[] { "rank", "score", "reasonCodes" })
        {
            JsonElement.DeepEquals(oldCandidate.GetProperty(field), currentCandidate.GetProperty(field)).ShouldBeTrue(field);
        }
    }

    public static IReadOnlyList<string> CompareCanonicalOutcomes(JsonElement retained, JsonElement supported)
        // Isolate the ordinary result/candidate comparison from storage, time and other matrix
        // checks. This focused comparison is not a full Story 6.7 parity assertion.
        => ReadCutoverComparator.Compare(ObserveOutcome(retained), ObserveOutcome(supported));

    private static ReadCutoverObservation ObserveOutcome(JsonElement body) => new(
        JsonSerializer.SerializeToElement(new
        {
            result = body.GetProperty("result"),
            candidates = body.GetProperty("candidates").EnumerateArray().Select(candidate => new
            {
                projectId = candidate.GetProperty("projectId"),
                rank = candidate.GetProperty("rank"),
                score = candidate.GetProperty("score"),
                reasonCodes = candidate.GetProperty("reasonCodes"),
            }),
        }),
        [], [], [], JsonSerializer.SerializeToElement<object?>(null), true)
        {
            SourceGlobalPositions = [],
            SourceSequenceNumbers = [],
            ProjectVersions = [],
        };
}
