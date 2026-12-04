// <copyright file="CreateProjectEndpointTests.Replay.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Server;

using Microsoft.AspNetCore.Builder;

using Shouldly;

using Xunit;

public sealed partial class CreateProjectEndpointTests
{
    /// <summary>Proves the retained HTTP adapter carries the retry to the processor without rewriting the original stream.</summary>
    [Fact]
    public async Task PostProject_MapsSameProjectAndKeyToRetainedProcessorReplayAsync()
    {
        const string key = "retained-create-replay";
        const string description = "Original safe description";
        const string setupMetadata = "safe-reference-001";
        const string tenant = "tenant-a";
        const string actor = "principal-a";

        ProjectIdentity identity = new(tenant, new ProjectId(ProjectIdValue));
        var processor = new ProjectsDomainProcessor(
            new CreationContractTimeProvider(), new AllowingProjectEventStoreAuthorizationValidator());
        List<IProjectEvent> stream = [];
        List<DomainResult> outcomes = [];

        Task<DomainResult> ProcessAsync(SubmitCommandRequest request)
            => processor.ProcessAsync(new CommandEnvelope(
                MessageId: request.MessageId,
                TenantId: request.Tenant,
                Domain: request.Domain,
                AggregateId: request.AggregateId,
                CommandType: request.CommandType,
                Payload: Encoding.UTF8.GetBytes(request.Payload.GetRawText()),
                CorrelationId: request.CorrelationId!,
                CausationId: null,
                UserId: actor,
                Extensions: request.Extensions), ProjectState.Empty.Apply(stream, identity));

        // This transport acknowledges submission, not the domain outcome. The actual
        // processor classifies the retry and the real event fold exposes its stored effect.
        CapturingEventStoreGatewayClient gateway = new(async request =>
        {
            DomainResult outcome = await ProcessAsync(request).ConfigureAwait(true);
            outcomes.Add(outcome);
            stream.AddRange(outcome.Events.Cast<IProjectEvent>());
            return new SubmitCommandResponse(request.CorrelationId ?? request.MessageId);
        });

        WebApplication app = await StartAppAsync(new EventStoreProjectCommandSubmitter(gateway), tenant, actor)
            .ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            foreach ((string currentDescription, string currentSetup) in new[]
            {
                (description, setupMetadata),
                ("A changed but valid description", "safe-reference-002"),
            })
            {
                using HttpRequestMessage request = RawCreateRequest(JsonSerializer.Serialize(new
                {
                    projectId = ProjectIdValue,
                    name = "Retained Create",
                    description = currentDescription,
                    setupMetadata = currentSetup,
                }), key);
                using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken)
                    .ConfigureAwait(true);
                response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            }

            gateway.Requests.Count.ShouldBe(2);
            gateway.Requests.ShouldAllBe(r => r.Tenant == tenant && r.AggregateId == ProjectIdValue && r.MessageId == key);
            gateway.Requests[1].Payload.GetProperty("setupMetadata").GetString().ShouldBe("safe-reference-002");
            gateway.Requests[1].Payload.GetProperty("description").GetString().ShouldBe("A changed but valid description");
            outcomes[0].IsSuccess.ShouldBeTrue();
            outcomes[1].IsNoOp.ShouldBeTrue();
            stream.OfType<ProjectCreated>().ShouldHaveSingleItem();
            ProjectState state = ProjectState.Empty.Apply(stream, identity);
            state.Description.ShouldBe(description);
            state.SetupMetadata.ShouldBe(setupMetadata);

            // Same identity and valid optional metadata, but the display name is in the
            // fingerprint. Check the processor's rejection, not a simulated Gateway status.
            DomainResult conflict = await ProcessAsync(gateway.Requests[0] with
            {
                Payload = JsonSerializer.SerializeToElement(new
                {
                    name = "Changed Display Name",
                    description,
                    setupMetadata,
                }),
            }).ConfigureAwait(true);
            conflict.IsRejection.ShouldBeTrue();
            conflict.Events.ShouldHaveSingleItem().ShouldBeOfType<ProjectCreationRejected>()
                .Reason.ShouldBe(ReferenceState.Conflict);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }
}
