namespace Hexalith.Projects.Server.Tests.Queries;

using System.Text.Json;
using System.Text.Json.Nodes;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Projections.ProjectReads;
using Hexalith.Projects.Server.Tests.Projections.ProjectReads;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed partial class SupportedProjectProjectionTests
{
    /// <summary>Every catalogued rejection validates identity and enum content before advancing persisted evidence.</summary>
    /// <param name="fault">The malformed or missing rejection field.</param>
    [Theory]
    [InlineData("tenant")]
    [InlineData("project")]
    [InlineData("reason")]
    [InlineData("missing-tenant")]
    [InlineData("missing-project")]
    [InlineData("missing-reason")]
    public async Task RejectionNoOpWithInvalidOrMissingContentCannotAdvanceSequence(string fault)
    {
        // ProjectCreationRejected carries no ProjectId, so the project faults do not apply to it.
        foreach (Type type in ProjectReadProjectionHandler.NoOpEventTypes.Where(type => type != typeof(ProjectChatBotAuthorityRejected)
            && type.Name.EndsWith("Rejected", StringComparison.Ordinal)
            && (fault is not ("project" or "missing-project") || type != typeof(ProjectCreationRejected))))
        {
            SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
            await fixture.SeedAsync("project-a");
            ProjectionEventDto item = SupportedProjectReadFixture.Event(ValidNoOp(type), 3, 102);
            JsonObject content = JsonNode.Parse(item.Payload)!.AsObject();
            if (fault == "tenant") { content["tenantId"] = "foreign-tenant"; }
            else if (fault == "project") { content["projectId"] = JsonSerializer.SerializeToNode(new ProjectId("foreign-project"), SupportedProjectReadFixture.Json); }
            else if (fault == "reason") { content["reason"] = 999; }
            else
            {
                string field = fault switch { "missing-tenant" => "tenantId", "missing-project" => "projectId", _ => "reason" };
                content.Remove(field).ShouldBeTrue($"{type.Name} must serialize its required {field} field.");
            }
            item = item with { Payload = JsonSerializer.SerializeToUtf8Bytes(content) };
            (await fixture.Projection.ProjectAsync(new("tenant-a", "projects", "project-a", [item]), "invalid-rejection", TestContext.Current.CancellationToken))
                .Status.ShouldBe(ProjectionDispatchStatus.Failed);
            ProjectReadModel persisted = fixture.Store.Snapshot<ProjectReadModel>(ProjectReadModelKeys.StoreName, ProjectReadModelKeys.Detail("tenant-a", "project-a"))!;
            persisted.Sequence.ShouldBe(2);
            persisted.Freshness.ShouldBe(EvidenceFreshnessState.Unavailable);
        }
    }

    /// <summary>Case-insensitive duplicate fields cannot substitute a different persisted value.</summary>
    [Fact]
    public async Task CaseVariantDuplicatePayloadKeysFailContentValidation()
    {
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        await fixture.SeedAsync("project-a");
        ProjectionEventDto item = SupportedProjectReadFixture.Request("project-a").Events[0];
        JsonObject content = JsonNode.Parse(item.Payload)!.AsObject();
        content["Name"] = "Conflicting name";
        item = item with { Payload = JsonSerializer.SerializeToUtf8Bytes(content) };
        (await fixture.Projection.ProjectAsync(new("tenant-a", "projects", "project-a", [item]), "duplicate-key", TestContext.Current.CancellationToken))
            .Status.ShouldBe(ProjectionDispatchStatus.Failed);
        ProjectReadModel persisted = fixture.Store.Snapshot<ProjectReadModel>(ProjectReadModelKeys.StoreName, ProjectReadModelKeys.Detail("tenant-a", "project-a"))!;
        persisted.Sequence.ShouldBe(2);
        persisted.Freshness.ShouldBe(EvidenceFreshnessState.Unavailable);
    }

    /// <summary>Merging a rebuild into an absent index never throws a null-reference exception even when GlobalPosition is non-positive.</summary>
    /// <param name="globalPosition">The non-positive global position boundary to verify.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MergeRebuildIndexWithEmptyIndexAndNonPositiveGlobalPositionAvoidsNullReference(long globalPosition)
    {
        DateTimeOffset verifiedAt = SupportedProjectReadFixture.EventTime;
        ProjectDetailItem detail = new(
            "tenant-a",
            "project-a",
            "Project project-a",
            null,
            null,
            null,
            null,
            [],
            [],
            ProjectLifecycle.Active,
            verifiedAt,
            verifiedAt,
            1);
        ProjectReadModel rebuilt = new(
            "tenant-a",
            "project-a",
            detail,
            1,
            globalPosition,
            verifiedAt,
            EvidenceFreshnessState.Current);

        ProjectReadIndex mergedEmpty = ProjectReadProjectionHandler.MergeRebuildIndex("tenant-a", "project-a", rebuilt, existingIndex: null);
        mergedEmpty.TenantId.ShouldBe("tenant-a");
        mergedEmpty.ProjectIds.ShouldBe(["project-a"]);
        mergedEmpty.GlobalPosition.ShouldBe(0);
        mergedEmpty.LastVerifiedAt.ShouldBe(verifiedAt);
        mergedEmpty.UnavailableProjectIds.ShouldBeEmpty();

        DateTimeOffset existingTimestamp = verifiedAt.AddMinutes(5);
        ProjectReadIndex existing = new("tenant-a", ["project-b"], 500, existingTimestamp)
        {
            UnavailableProjectIds = ["project-a", "project-c"],
        };
        ProjectReadIndex mergedExisting = ProjectReadProjectionHandler.MergeRebuildIndex("tenant-a", "project-a", rebuilt, existing);
        mergedExisting.ProjectIds.ShouldBe(["project-a", "project-b"]);
        mergedExisting.GlobalPosition.ShouldBe(500);
        mergedExisting.LastVerifiedAt.ShouldBe(existingTimestamp);
        mergedExisting.UnavailableProjectIds.ShouldBe(["project-c"]);
    }

    /// <summary>Forensic exclusion control: unexpected handler/store failures inside PrepareRebuildAsync map to Indeterminate rather than HTTP 500.</summary>
    [Fact]
    public async Task PrepareRebuildHandlerFailureReturnsIndeterminateOutcomeInsteadOfEscapingAsHttp500()
    {
        InMemoryReadModelStore batchStore = new();
        ThrowingReadModelStore failingReadStore = new();
        ProjectReadProjectionHandler handler = new(failingReadStore, batchStore);
        DomainProjectionIdentityOptions identity = new() { AppId = "projects", ServiceVersion = "v1" };
        string fingerprint = ProjectionRouteCatalogFingerprint.Compute(
            identity.AppId,
            identity.ServiceVersion,
            [new("projects", handler.ProjectionType)]);

        ServiceCollection services = new();
        services.AddSingleton<IAsyncDomainProjectionHandler>(handler);
        services.AddSingleton<IReadModelStore>(failingReadStore);
        services.AddSingleton<IReadModelBatchStore>(batchStore);
        using ServiceProvider provider = services.BuildServiceProvider();

        ProjectionRequest request = SupportedProjectReadFixture.Request("project-a") with { RebuildSourceHeadSequence = 2 };
        ProjectionDispatchRequest dispatch = new(request, [handler.ProjectionType], "rebuild-handler-fault", fingerprint);
        ProjectionDispatchResponse response = await DomainProjectionDispatcher.RebuildAsync(
            provider,
            dispatch,
            new ProjectionDispatchOptions(),
            identity,
            TestContext.Current.CancellationToken);

        response.Version.ShouldBe(ProjectionDispatchProtocol.Version);
        ProjectionDispatchOutcome outcome = response.Outcomes.ShouldHaveSingleItem();
        outcome.ProjectionType.ShouldBe("project-reads");
        outcome.Status.ShouldBe(ProjectionDispatchStatus.Indeterminate);
        outcome.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.HandlerFailure);
    }
}
