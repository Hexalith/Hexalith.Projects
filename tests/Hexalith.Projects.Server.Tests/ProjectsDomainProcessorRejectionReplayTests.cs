// <copyright file="ProjectsDomainProcessorRejectionReplayTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Replay;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Ui;

using Shouldly;

using Xunit;

/// <summary>Checks which Project rejection events can advance replay without mutating state.</summary>
public sealed class ProjectsDomainProcessorRejectionReplayTests
{
    private const string TenantId = "tenant-a";
    private const string ProjectId = "01HZ9K8YQ3W6V2N4R7T5P0X1AB";

    /// <summary>Scoped rejection events require both identifiers even though they never mutate state.</summary>
    /// <param name="eventType">The scoped rejection contract.</param>
    [Theory]
    [InlineData(typeof(ProjectArchiveRejected))]
    [InlineData(typeof(ProjectReferenceLinkRejected))]
    [InlineData(typeof(ProjectReferenceUnlinkRejected))]
    [InlineData(typeof(ProjectResolutionConfirmationRejected))]
    [InlineData(typeof(ProjectRestoreRejected))]
    [InlineData(typeof(ProjectSetupUpdateRejected))]
    public async Task ReplayRequiresBothStreamIdentifiersForScopedRejectionsAsync(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);

        string[] malformedIdentity =
        [
            """{}""",
            """{"tenantId":"tenant-a"}""",
            """{"projectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB"}""",
            """{"tenantId":"tenant-a","projectId":null}""",
            """{"tenantId":"tenant-a","projectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB","ProjectId":null}""",
            """{"tenantId":null,"projectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB"}""",
            """{"tenantId":"tenant-a","projectId":123}""",
            """{"tenantId":" ","projectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB"}""",
            """{"tenantId":"other-tenant","TenantId":"tenant-a","projectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB"}""",
        ];
        foreach (string payload in malformedIdentity)
        {
            AssertFailure(await ReplayAsync(eventType, payload).ConfigureAwait(true),
                eventType, AggregateReconstructionErrorCategory.DeserializationFailed);
        }

        AssertFailure(await ReplayAsync(eventType,
            """{"tenantId":"tenant-a","projectId":"01HZ9K8YQ3W6V2N4R7T5P0X1ZZ"}""").ConfigureAwait(true),
            eventType, AggregateReconstructionErrorCategory.ApplyFailed);

        AssertNoOp(await ReplayAsync(eventType,
            """{"TenantId":"tenant-a","ProjectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB"}""").ConfigureAwait(true));
    }

    /// <summary>Creation keeps optional Project identity and ChatBot rejection keeps its reason-only format.</summary>
    [Fact]
    public async Task ReplayPreservesRejectionsWithOptionalIdentityAsync()
    {
        Type creation = typeof(ProjectCreationRejected);
        AssertNoOp(await ReplayAsync(creation, """{"tenantId":"tenant-a","reason":0}""").ConfigureAwait(true));
        AssertNoOp(await ReplayAsync(creation, """{"tenantId":"tenant-a","projectId":null,"reason":0}""").ConfigureAwait(true));
        AssertFailure(await ReplayAsync(creation, """{"reason":0}""").ConfigureAwait(true),
            creation, AggregateReconstructionErrorCategory.DeserializationFailed);

        AssertFailure(await ReplayAsync(creation,
            """{"tenantId":"tenant-a","projectId":null,"ProjectId":"01HZ9K8YQ3W6V2N4R7T5P0X1AB","reason":0}""").ConfigureAwait(true),
            creation, AggregateReconstructionErrorCategory.DeserializationFailed);

        Type chatBot = typeof(ProjectChatBotAuthorityRejected);
        AssertNoOp(await ReplayAsync(chatBot, """{"reasonCode":"invalid_grant"}""").ConfigureAwait(true));
        AssertFailure(await ReplayAsync(chatBot,
            """{"reasonCode":"invalid_grant","tenantId":"tenant-a","TenantId":"tenant-a"}""").ConfigureAwait(true),
            chatBot, AggregateReconstructionErrorCategory.DeserializationFailed);
    }

    /// <summary>A serialized rejection advances the created stream without changing any state.</summary>
    [Fact]
    public async Task RejectionPreservesTheCreatedStateAndMalformedIdentityStopsAtThePrefixAsync()
    {
        var created = new ProjectCreated(TenantId, ProjectId, "A populated Project", "Safe description", null,
            ProjectLifecycle.Active, "principal-a", "correlation", "task", "idempotency", "sha256:fingerprint", DateTimeOffset.UnixEpoch);
        var rejected = new ProjectSetupUpdateRejected(new(ProjectId), TenantId, ReferenceState.InvalidReference, "setup.goals", "correlation");
        var first = new ReplayEventEnvelope(1, typeof(ProjectCreated).FullName!, JsonSerializer.SerializeToUtf8Bytes(created, JsonSerializerOptions.Web),
            "json", 1, "created", null, null);
        var second = new ReplayEventEnvelope(2, typeof(ProjectSetupUpdateRejected).FullName!,
            JsonSerializer.SerializeToUtf8Bytes(rejected, JsonSerializerOptions.Web), "json", 1, "rejected", null, null);

        AggregateReconstructionResult prefix = await ReplayAsync(first).ConfigureAwait(true);
        prefix.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        prefix.LastAppliedSequenceNumber.ShouldBe(1L);
        ProjectState state = JsonSerializer.Deserialize<ProjectState>(prefix.StateJson!, JsonSerializerOptions.Web).ShouldNotBeNull();
        state.IsCreated.ShouldBeTrue();
        state.Name.ShouldBe(created.Name);

        AggregateReconstructionResult accepted = await ReplayAsync(first, second).ConfigureAwait(true);
        accepted.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        accepted.LastAppliedSequenceNumber.ShouldBe(2L);
        accepted.StateJson.ShouldBe(prefix.StateJson);

        var malformed = second with { Payload = """{"tenantId":"tenant-a","projectId":null}"""u8.ToArray() };
        AssertFailure(await ReplayAsync(first, malformed).ConfigureAwait(true),
            typeof(ProjectSetupUpdateRejected), AggregateReconstructionErrorCategory.DeserializationFailed, lastApplied: 1L);
    }

    private static Task<AggregateReconstructionResult> ReplayAsync(Type eventType, string payload)
        => ReplayAsync(new ReplayEventEnvelope(1, eventType.FullName!, Encoding.UTF8.GetBytes(payload), "json", 1, "rejection", null, null));

    private static Task<AggregateReconstructionResult> ReplayAsync(params ReplayEventEnvelope[] events)
    {
        ProjectsDomainProcessor processor = new(TimeProvider.System, new AllowingProjectEventStoreAuthorizationValidator());
        var request = new AggregateReconstructionRequest(TenantId, ProjectsServerModule.DomainName, "projects",
            ProjectId, events.Length, events, false, "rejection-replay");
        return processor.ReplayAsync(request, TestContext.Current.CancellationToken);
    }

    private static void AssertNoOp(AggregateReconstructionResult result)
    {
        result.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        result.LastAppliedSequenceNumber.ShouldBe(1L);
        JsonSerializer.Deserialize<ProjectState>(result.StateJson!, JsonSerializerOptions.Web)!.IsCreated.ShouldBeFalse();
    }

    private static void AssertFailure(AggregateReconstructionResult result, Type eventType, AggregateReconstructionErrorCategory error, long lastApplied = 0)
    {
        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(error);
        result.FailedSequenceNumber.ShouldBe(lastApplied + 1);
        result.FailedEventType.ShouldBe(eventType.FullName);
        result.LastAppliedSequenceNumber.ShouldBe(lastApplied);
        result.StateJson.ShouldBeNull();
    }
}
