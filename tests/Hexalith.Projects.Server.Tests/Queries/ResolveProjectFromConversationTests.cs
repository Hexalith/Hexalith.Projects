// <copyright file="ResolveProjectFromConversationTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Queries;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using ConversationId = Hexalith.Conversations.Contracts.Identifiers.ConversationId;
using ConversationTenantId = Hexalith.Conversations.Contracts.Identifiers.TenantId;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectList;
using Hexalith.Projects.Projections.TenantAccess;
using Hexalith.Projects.Resolution;
using Hexalith.Projects.Server;
using Hexalith.Projects.Server.Conversations;
using Hexalith.Projects.Server.Folders;
using Hexalith.Projects.Testing.Leakage;
using Hexalith.Projects.Testing.TenantIsolation;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

/// <summary>
/// Story 4.2 Tier-2 endpoint tests for <c>GET /api/v1/projects/resolution/from-conversation</c>.
/// Exercises the host composition end-to-end: tenant-level authorize, single-conversation Pattern-A
/// ACL read, tenant-scoped project enumeration, pure evidence mapping, and the Story 4.1 engine call.
/// Covers happy paths, Idempotency-Key rejection, freshness/includeArchived validation, malformed and
/// missing conversation id safe-denial 404, read-model-unavailable 503, header echo, cross-tenant
/// isolation, and no-payload-leakage across outcomes.
/// </summary>
public sealed class ResolveProjectFromConversationTests
{
    private const string TenantA = "tenant-a";
    private const string PrincipalA = "principal-a";
    private const string ProjectAId = "project-a";
    private const string ProjectBId = "project-b";
    private const string ConversationIdValue = "conversation-001";
    private const string CorrelationIdValue = "corr-001";

    [Fact]
    public async Task Resolve_HappyPath_SingleCandidate_Returns200()
    {
        WebApplication app = await StartAppAsync(
            metadata: Linked(ProjectAId),
            rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            response.Headers.GetValues("X-Correlation-Id").Single().ShouldBe(CorrelationIdValue);
            response.Headers.GetValues("X-Hexalith-Freshness").Single().ShouldBe("eventually_consistent");

            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("result").GetString().ShouldBe("SingleCandidate");
            JsonElement candidates = document.RootElement.GetProperty("candidates");
            candidates.GetArrayLength().ShouldBe(1);
            candidates[0].GetProperty("projectId").GetString().ShouldBe(ProjectAId);
            candidates[0].GetProperty("reasonCodes")[0].GetString().ShouldBe("ConversationLinked");
            document.RootElement.TryGetProperty("tenantId", out _).ShouldBeFalse("FS-8/SM-3: tenant authority must never appear on the wire.");
            Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakageInText(body));
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_NoQualifyingEvidence_Returns200NoMatch()
    {
        WebApplication app = await StartAppAsync(
            metadata: new ConversationResolutionMetadata(ConversationIdValue, LinkedProjectId: null, SafeLabel: "Unrelated", ReferenceState.Included),
            rows: [Row(ProjectAId, "Project Alpha"), Row(ProjectBId, "Project Beta")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("result").GetString().ShouldBe("NoMatch");
            document.RootElement.GetProperty("candidates").GetArrayLength().ShouldBe(0);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_TwoQualifyingProjects_Returns200MultipleCandidates()
    {
        WebApplication app = await StartAppAsync(
            metadata: new ConversationResolutionMetadata(ConversationIdValue, LinkedProjectId: ProjectAId, SafeLabel: "Project Beta", ReferenceState.Included),
            rows: [Row(ProjectAId, "Project Alpha"), Row(ProjectBId, "Project Beta")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("result").GetString().ShouldBe("MultipleCandidates");
            document.RootElement.GetProperty("candidates").GetArrayLength().ShouldBe(2);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_IdempotencyKeyPresent_ReturnsValidationProblem()
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpRequestMessage request = Request();
            request.Headers.Add("Idempotency-Key", "idem-should-be-rejected");
            HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("category").GetString().ShouldBe("validation_error");
            document.RootElement.GetProperty("details").GetProperty("rejectedField").GetString().ShouldBe("idempotency_key");
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_IdempotencyKeyPresentAndUnauthorized_ReturnsSafeDenial404()
    {
        // Authorization runs before Idempotency-Key validation: an unauthorized caller must never
        // receive validation feedback that probes the rejection path.
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")], seedTenantAccess: false).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpRequestMessage request = Request();
            request.Headers.Add("Idempotency-Key", "idem-leaked-through-rejection?");
            HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_StricterFreshnessRequested_ReturnsValidationProblem()
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpRequestMessage request = Request();
            request.Headers.Add("X-Hexalith-Freshness", "strong");
            HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("details").GetProperty("rejectedField").GetString().ShouldBe("freshness");
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_InvalidIncludeArchived_ReturnsValidationProblem()
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(
                Request($"/api/v1/projects/resolution/from-conversation?conversationId={ConversationIdValue}&includeArchived=maybe"),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("details").GetProperty("rejectedField").GetString().ShouldBe("includeArchived");
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_MissingConversationId_ReturnsSafeDenial404()
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(
                Request("/api/v1/projects/resolution/from-conversation"),
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("..")]
    [InlineData("bad/slash")]
    [InlineData("bad char")]
    public async Task Resolve_MalformedConversationId_ReturnsSafeDenial404(string malformed)
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(
                Request($"/api/v1/projects/resolution/from-conversation?conversationId={Uri.EscapeDataString(malformed)}"),
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Resolve_ListReadModelUnavailable_Returns503(bool includeCorrelation)
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [], listThrows: true).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = Request();
            if (!includeCorrelation) request.Headers.Remove("X-Correlation-Id");
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string correlationId = response.Headers.GetValues("X-Correlation-Id").Single();
            if (includeCorrelation) correlationId.ShouldBe(CorrelationIdValue);
            else ByteAether.Ulid.Ulid.IsValid(correlationId).ShouldBeTrue();
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
            response.Headers.Vary.ShouldContain("Authorization");
            response.Headers.Vary.ShouldContain("Cookie");
            using JsonDocument document = JsonDocument.Parse(body);
            document.RootElement.GetProperty("correlationId").GetString().ShouldBe(correlationId);
            document.RootElement.GetProperty("category").GetString().ShouldBe("read_model_unavailable");
            document.RootElement.GetProperty("retryable").GetBoolean().ShouldBeTrue();
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_AuthoritativeTenantIdMissing_ReturnsSafeDenial404()
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")], tenantId: null, principalId: null).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            body.ShouldNotContain(TenantA);
            body.ShouldNotContain(PrincipalA);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_IncludeArchivedTrue_IncludesArchivedCandidate()
    {
        WebApplication app = await StartAppAsync(
            metadata: Linked(ProjectAId),
            rows: [Row(ProjectAId, "Project Alpha", ProjectLifecycle.Archived)]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };

            HttpResponseMessage excludedByDefault = await client.SendAsync(Request(), TestContext.Current.CancellationToken).ConfigureAwait(true);
            using (JsonDocument document = JsonDocument.Parse(await excludedByDefault.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)))
            {
                document.RootElement.GetProperty("result").GetString().ShouldBe("NoMatch");
            }

            HttpResponseMessage includedWhenRequested = await client.SendAsync(
                Request($"/api/v1/projects/resolution/from-conversation?conversationId={ConversationIdValue}&includeArchived=true"),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
            using (JsonDocument document = JsonDocument.Parse(await includedWhenRequested.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)))
            {
                document.RootElement.GetProperty("result").GetString().ShouldBe("SingleCandidate");
                document.RootElement.GetProperty("candidates")[0].GetProperty("projectId").GetString().ShouldBe(ProjectAId);
            }
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_ResponseHeaders_HaveCorrelationAndFreshness()
    {
        WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            response.Headers.GetValues("X-Correlation-Id").Single().ShouldBe(CorrelationIdValue);
            response.Headers.GetValues("X-Hexalith-Freshness").Single().ShouldBe("eventually_consistent");
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_CrossTenantConversation_YieldsNoCandidate()
    {
        // A conversation in another tenant is refused in-scope by the ACL (fail-closed Unavailable),
        // so it can never yield a candidate from the authoritative tenant's projects.
        WebApplication app = await StartAppAsync(
            metadata: ConversationResolutionMetadata.FailClosed(ConversationIdValue, ReferenceState.Unavailable),
            rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };

            await ProjectTenantIsolationConformance.AssertNoLeakageAsync(
                [
                    new ProjectTenantIsolationSurface(
                        "resolve-from-cross-tenant-conversation",
                        async ct =>
                        {
                            HttpResponseMessage response = await client.SendAsync(Request(), ct).ConfigureAwait(false);
                            string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                            using JsonDocument document = JsonDocument.Parse(body);
                            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
                            bool leaked = document.RootElement.TryGetProperty("candidates", out _)
                                || body.Contains(ProjectAId, StringComparison.Ordinal);
                            return leaked
                                ? ProjectTenantIsolationResult.Leak("resolve-endpoint", null, ProjectAId)
                                : ProjectTenantIsolationResult.NoLeak("resolve-endpoint");
                        }),
                ],
                TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(ReferenceState.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ReferenceState.Stale, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ReferenceState.Unauthorized, HttpStatusCode.NotFound)]
    [InlineData(ReferenceState.Excluded, HttpStatusCode.NotFound)]
    public async Task Resolve_ConversationOwnerEvidenceDistinguishesUnavailableFromDenial(ReferenceState ownerState, HttpStatusCode expected)
    {
        ProjectReadTestFolders folders = new();
        WebApplication app = await StartAppAsync(
            metadata: new(ConversationIdValue, ProjectAId, "Private label", ownerState),
            rows: [Row(ProjectAId, "Private label")], folderDirectory: folders).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = Request();
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
            response.StatusCode.ShouldBe(expected);
            string raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            using JsonDocument body = JsonDocument.Parse(raw);
            body.RootElement.TryGetProperty("candidates", out _).ShouldBeFalse();
            if (expected == HttpStatusCode.ServiceUnavailable)
            {
                body.RootElement.GetProperty("code").GetString().ShouldBe("read_model_unavailable");
                body.RootElement.GetProperty("retryable").GetBoolean().ShouldBeTrue();
            }
            raw.ShouldNotContain("Private label");
            raw.ShouldNotContain(ProjectAId);
            ((StubProjectListReadModel)app.Services.GetRequiredService<IProjectListReadModel>()).Reads.ShouldBe(0);
            folders.Reads.ShouldBe(0);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Resolve_ScoresAndFiltersUsingTheFinalAuthorizedDetail(bool wrongProject)
    {
        int observations = 0;
        WebApplication app = await StartAppAsync(
            metadata: new(ConversationIdValue, ProjectAId, "Stale label", ReferenceState.Included),
            rows: [Row(ProjectAId, "Stale label")],
            detailOverride: detail => Interlocked.Increment(ref observations) % 2 == 1 ? detail : detail with
            {
                ProjectId = wrongProject ? ProjectBId : detail.ProjectId,
                Name = "New label",
                Lifecycle = ProjectLifecycle.Archived,
            }).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage ordinaryRequest = Request();
            using HttpResponseMessage ordinary = await client.SendAsync(ordinaryRequest, TestContext.Current.CancellationToken).ConfigureAwait(true);
            using JsonDocument ordinaryBody = JsonDocument.Parse(await ordinary.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            observations.ShouldBe(2);
            if (wrongProject)
            {
                ordinary.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
                ordinaryBody.RootElement.TryGetProperty("candidates", out _).ShouldBeFalse();
                return;
            }
            ordinary.StatusCode.ShouldBe(HttpStatusCode.OK);
            ordinaryBody.RootElement.GetProperty("result").GetString().ShouldBe("NoMatch");

            using HttpRequestMessage archiveRequest = Request($"/api/v1/projects/resolution/from-conversation?conversationId={ConversationIdValue}&includeArchived=true");
            using HttpResponseMessage archive = await client.SendAsync(archiveRequest, TestContext.Current.CancellationToken).ConfigureAwait(true);
            archive.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument archiveBody = JsonDocument.Parse(await archive.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            JsonElement candidate = archiveBody.RootElement.GetProperty("candidates").EnumerateArray().Single();
            candidate.GetProperty("projectId").GetString().ShouldBe(ProjectAId);
            candidate.GetProperty("reasonCodes").EnumerateArray().Select(code => code.GetString()).ShouldBe(["ConversationLinked"]);
            observations.ShouldBe(4);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task Resolve_ResponseBody_HasNoLeakageAcrossOutcomes()
    {
        foreach ((string label, Func<HttpClient, Task<HttpResponseMessage>> send) in new (string, Func<HttpClient, Task<HttpResponseMessage>>)[]
            {
                ("happy", c => c.SendAsync(Request(), TestContext.Current.CancellationToken)),
                ("idempotencyRejected", c => c.SendAsync(WithHeader(Request(), "Idempotency-Key", "idem-x"), TestContext.Current.CancellationToken)),
                ("freshnessRejected", c => c.SendAsync(WithHeader(Request(), "X-Hexalith-Freshness", "strong"), TestContext.Current.CancellationToken)),
                ("missingConversation", c => c.SendAsync(Request("/api/v1/projects/resolution/from-conversation"), TestContext.Current.CancellationToken)),
            })
        {
            WebApplication app = await StartAppAsync(metadata: Linked(ProjectAId), rows: [Row(ProjectAId, "Project Alpha")]).ConfigureAwait(true);
            try
            {
                using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
                HttpResponseMessage response = await send(client).ConfigureAwait(true);
                string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
                Should.NotThrow(
                    () => NoPayloadLeakageAssertions.AssertNoLeakageInText(body),
                    $"label={label} status={response.StatusCode}");
            }
            finally
            {
                await StopAsync(app).ConfigureAwait(true);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExactProjectReadDenialIsFilteredAndRetryableIsUnavailable(bool retryable)
    {
        var validator = new ProjectReadTestAuthorization { Decision = request => request.ProjectId == ProjectAId
            ? retryable ? EventStoreAuthorizationValidationResult.Unavailable() : EventStoreAuthorizationValidationResult.Denied()
            : EventStoreAuthorizationValidationResult.Allowed("test") };
        WebApplication app = await StartAppAsync(Linked(ProjectAId), [Row(ProjectAId, "Project Alpha")], projectAuthorization: validator);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(retryable ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(ProjectAId);
        }
        finally { await StopAsync(app); }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LateProjectOrScopeRevocationDuringCandidateOwnerReadIsWithheld(bool scope, bool retryable)
    {
        int revoked = 0;
        int projectReads = 0, scopeReads = 0;
        var validator = new ProjectReadTestAuthorization { Decision = request =>
        {
            if (request.ProjectId is null) Interlocked.Increment(ref scopeReads); else Interlocked.Increment(ref projectReads);
            return Volatile.Read(ref revoked) != 0 && (scope ? request.ProjectId is null : request.ProjectId == ProjectAId)
                ? retryable ? EventStoreAuthorizationValidationResult.Unavailable() : EventStoreAuthorizationValidationResult.Denied()
                : EventStoreAuthorizationValidationResult.Allowed("test");
        } };
        var folders = new ProjectReadTestFolders { OnRead = _ => { Interlocked.Exchange(ref revoked, 1); return Task.CompletedTask; } };
        WebApplication app = await StartAppAsync(Linked(ProjectAId), [Row(ProjectAId, "Project Alpha")],
            projectAuthorization: validator, folderDirectory: folders);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(retryable ? HttpStatusCode.ServiceUnavailable : scope ? HttpStatusCode.NotFound : HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(ProjectAId);
            projectReads.ShouldBe(2); if (!retryable) scopeReads.ShouldBe(2);
        }
        finally { await StopAsync(app); }
    }

    [Theory]
    [InlineData(ProjectFolderValidationOutcome.Archived)]
    [InlineData(ProjectFolderValidationOutcome.ValidationFailed)]
    [InlineData(ProjectFolderValidationOutcome.Denied)]
    [InlineData(ProjectFolderValidationOutcome.Unavailable)]
    public async Task CandidateCommittedFolderRequiresActualOwnerAcceptance(ProjectFolderValidationOutcome outcome)
    {
        var folders = new ProjectReadTestFolders { RequireCorrelation = true };
        folders.Outcomes["folder-" + ProjectAId] = outcome;
        WebApplication app = await StartAppAsync(Linked(ProjectAId), [Row(ProjectAId, "Project Alpha")], folderDirectory: folders);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = Request(); request.Headers.Remove("X-Correlation-Id");
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(outcome == ProjectFolderValidationOutcome.Unavailable ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(ProjectAId);
            folders.Reads.ShouldBe(1);
        }
        finally { await StopAsync(app); }
    }

    [Fact]
    public async Task ActiveFolderlessProjectIsOutsideRetainedResolution()
    {
        var folders = new ProjectReadTestFolders();
        WebApplication app = await StartAppAsync(Linked(ProjectAId), [Row(ProjectAId, "Project Alpha")], folderDirectory: folders, seedFolder: false);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("result").GetString().ShouldBe("NoMatch");
            body.RootElement.GetProperty("candidates").GetArrayLength().ShouldBe(0);
            folders.Reads.ShouldBe(0);
        }
        finally { await StopAsync(app); }
    }

    [Fact]
    public async Task FinalCandidateFolderRevocationIsUsedBeforeLegacyDisclosure()
    {
        var folders = new ProjectReadTestFolders();
        folders.OnRead = id => { if (folders.Reads == 2) folders.Deny(id); return Task.CompletedTask; };
        WebApplication app = await StartAppAsync(Linked(ProjectAId), [Row(ProjectAId, "Project Alpha")], folderDirectory: folders);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using var response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(ProjectAId);
            folders.Reads.ShouldBe(2);
        }
        finally { await StopAsync(app); }
    }

    [Fact]
    public async Task AuthorizedDetailCanMatchDespiteAnOlderDiscoveryName()
    {
        const string MatchingName = "Matching name";
        ProjectReadTestFolders folders = new();
        ProjectReadTestAuthorization validator = new()
        {
            Decision = request => request.ProjectId == ProjectBId
                ? EventStoreAuthorizationValidationResult.Denied()
                : EventStoreAuthorizationValidationResult.Allowed("test"),
        };
        WebApplication app = await StartAppAsync(
            metadata: new(ConversationIdValue, null, MatchingName, ReferenceState.Included),
            rows: [Row(ProjectAId, "Previous name"), Row(ProjectBId, MatchingName), Row("nonmatch", "Different name")],
            projectAuthorization: validator,
            folderDirectory: folders,
            detailOverride: detail => detail.ProjectId == ProjectAId ? detail with { Name = MatchingName } : detail);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("candidates").EnumerateArray()
                .Select(candidate => candidate.GetProperty("projectId").GetString()).ShouldBe([ProjectAId]);
            folders.Reads.ShouldBe(2);
        }
        finally { await StopAsync(app); }
    }

    [Fact]
    public async Task LinkedProjectIsDiscoveredBeforeItsListRowExists()
    {
        WebApplication app = await StartAppAsync(Linked(ProjectAId), [], detailRows: [Row(ProjectAId, "Linked Project")]);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            JsonElement candidate = body.RootElement.GetProperty("candidates").EnumerateArray().Single();
            candidate.GetProperty("projectId").GetString().ShouldBe(ProjectAId);
        }
        finally { await StopAsync(app); }
    }

    [Theory]
    [InlineData(200, HttpStatusCode.OK)]
    [InlineData(201, HttpStatusCode.ServiceUnavailable)]
    public async Task NameDiscoveryChecksTheExactAuthorizationLimit(int rows, HttpStatusCode expected)
    {
        const string MatchingName = "Matching name";
        int exact = 0;
        ProjectReadTestAuthorization validator = new()
        {
            Decision = request =>
            {
                if (request.ProjectId is not null) Interlocked.Increment(ref exact);
                return EventStoreAuthorizationValidationResult.Allowed("test");
            },
        };
        ProjectReadTestFolders folders = new();
        WebApplication app = await StartAppAsync(
            metadata: new(ConversationIdValue, null, MatchingName, ReferenceState.Included),
            rows: Enumerable.Range(0, rows).Select(index => Row($"p{index}", "Previous name")).ToArray(),
            projectAuthorization: validator,
            folderDirectory: folders);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpResponseMessage response = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(expected);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            if (expected == HttpStatusCode.OK)
            {
                using JsonDocument parsed = JsonDocument.Parse(body);
                parsed.RootElement.GetProperty("candidates").GetArrayLength().ShouldBe(0);
                exact.ShouldBe(rows);
            }
            else
            {
                body.ShouldNotContain("candidates");
                exact.ShouldBe(0);
            }

            folders.Reads.ShouldBe(0);
        }
        finally { await StopAsync(app); }
    }

    /// <summary>Distinguishes retained cap refusal from supported incomplete coverage.</summary>
    /// <param name="population">The number of otherwise eligible Projects found in the Tenant.</param>
    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    public async Task DiscoveryLimitDoesNotNormalizeConversationResponsesAsync(int population)
    {
        string matchingId = AdvisoryDiscoveryLimitComparison.ProjectId(population - 1);
        ProjectListItem[] rows = Enumerable.Range(0, population)
            .Select(AdvisoryDiscoveryLimitComparison.ProjectId).Select(id => Row(id, "Project " + id)).ToArray();
        WebApplication app = await StartAppAsync(
            new(ConversationIdValue, null, "Project " + matchingId, ReferenceState.Included),
            rows, principalId: AdvisoryDiscoveryLimitComparison.Actor).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
            using var request = Request();
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
            using JsonDocument retained = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            var supported = await AdvisoryDiscoveryLimitComparison.ObserveSupportedAsync(population, ConversationIdValue)
                .ConfigureAwait(true);
            supported.Status.ShouldBe(HttpStatusCode.OK);
            if (population == 200)
            {
                response.StatusCode.ShouldBe(HttpStatusCode.OK);
                AdvisoryDiscoveryLimitComparison.AssertCompleteSameCandidate(retained.RootElement, supported.Body, matchingId);
                return;
            }

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            JsonElement safeProblem = JsonSerializer.SerializeToElement(new
            {
                type = "https://hexalith.dev/errors/projects/read_model_unavailable",
                title = "Read model unavailable",
                status = 503,
                category = "read_model_unavailable",
                code = "read_model_unavailable",
                message = "The read model is temporarily unavailable.",
                correlationId = CorrelationIdValue,
                retryable = true,
                clientAction = "retry",
                details = new { visibility = "metadata_only" },
            });
            JsonElement.DeepEquals(retained.RootElement, safeProblem).ShouldBeTrue();
            AdvisoryDiscoveryLimitComparison.AssertNoParityCredit("resolve-conversation", response.StatusCode,
                retained.RootElement, supported.Status, supported.Body);
        }
        finally { await StopAsync(app).ConfigureAwait(true); }
    }

    [Fact]
    public async Task OnlySignaledLegacyProjectsSpendTheFourWorkerOwnerBudget()
    {
        int active = 0, maximum = 0, exact = 0;
        var rows = Enumerable.Range(0, 8).Select(n => Row($"p{n}", "Matching name")).ToArray();
        var folders = new ProjectReadTestFolders { OnRead = async _ =>
        {
            int current = Interlocked.Increment(ref active);
            int seen; do { seen = Volatile.Read(ref maximum); if (seen >= current) break; } while (Interlocked.CompareExchange(ref maximum, current, seen) != seen);
            await Task.Delay(20, TestContext.Current.CancellationToken).ConfigureAwait(false); Interlocked.Decrement(ref active);
        } };
        var validator = new ProjectReadTestAuthorization { Decision = request =>
        {
            if (request.ProjectId is not null) Interlocked.Increment(ref exact);
            return EventStoreAuthorizationValidationResult.Allowed("test");
        } };
        WebApplication app = await StartAppAsync(new(ConversationIdValue, null, "Matching name", ReferenceState.Included), rows,
            projectAuthorization: validator, folderDirectory: folders);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            (await client.SendAsync(Request(), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
            maximum.ShouldBeInRange(1, 4); folders.Reads.ShouldBe(16); exact.ShouldBe(16);
            folders.OnRead = _ => Task.Delay(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            using HttpResponseMessage timedOut = await client.SendAsync(Request(), TestContext.Current.CancellationToken);
            timedOut.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            timedOut.Headers.GetValues("X-Correlation-Id").Single().ShouldBe(CorrelationIdValue);
            timedOut.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
            timedOut.Headers.Vary.ShouldContain("Authorization");
            timedOut.Headers.Vary.ShouldContain("Cookie");
            using JsonDocument timeoutBody = JsonDocument.Parse(await timedOut.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            timeoutBody.RootElement.GetProperty("correlationId").GetString().ShouldBe(CorrelationIdValue);
            elapsed.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(4));
        }
        finally { await StopAsync(app); }
        exact = 0;
        app = await StartAppAsync(new(ConversationIdValue, null, null, ReferenceState.Included), rows,
            projectAuthorization: validator, folderDirectory: folders);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            (await client.SendAsync(Request(), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
            exact.ShouldBe(0);
        }
        finally { await StopAsync(app); }
    }

    private static ConversationResolutionMetadata Linked(string projectId)
        => new(ConversationIdValue, projectId, SafeLabel: null, ReferenceState.Included);

    private static ProjectListItem Row(string projectId, string name, ProjectLifecycle lifecycle = ProjectLifecycle.Active)
        => new(TenantA, projectId, name, lifecycle, Sequence: 1, CreatedAt: DateTimeOffset.UnixEpoch, UpdatedAt: DateTimeOffset.UnixEpoch);

    private static HttpRequestMessage Request(string? url = null)
    {
        HttpRequestMessage request = new(HttpMethod.Get, url ?? $"/api/v1/projects/resolution/from-conversation?conversationId={ConversationIdValue}");
        request.Headers.Add("X-Correlation-Id", CorrelationIdValue);
        return request;
    }

    private static HttpRequestMessage WithHeader(HttpRequestMessage request, string name, string value)
    {
        request.Headers.Add(name, value);
        return request;
    }

    private static async Task<WebApplication> StartAppAsync(
        ConversationResolutionMetadata metadata,
        IReadOnlyList<ProjectListItem> rows,
        string? tenantId = TenantA,
        string? principalId = PrincipalA,
        bool seedTenantAccess = true,
        bool listThrows = false, ProjectReadTestAuthorization? projectAuthorization = null,
        ProjectReadTestFolders? folderDirectory = null, bool seedFolder = true,
        Func<ProjectDetailItem, ProjectDetailItem>? detailOverride = null,
        IReadOnlyList<ProjectListItem>? detailRows = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration["urls"] = "http://127.0.0.1:0";
        builder.Services.AddProjectsServer();
        builder.Services.RemoveAll<IProjectFolderDirectory>();
        builder.Services.AddSingleton<IProjectFolderDirectory>(folderDirectory ?? new ProjectReadTestFolders());
        builder.Services.RemoveAll<IProjectEventStoreAuthorizationValidator>();
        builder.Services.AddSingleton<IProjectEventStoreAuthorizationValidator>(projectAuthorization ?? new ProjectReadTestAuthorization());
        builder.Services.RemoveAll<IProjectDaprPolicyEvidenceProvider>();
        builder.Services.AddSingleton<IProjectDaprPolicyEvidenceProvider, AllowingProjectDaprPolicyEvidenceProvider>();
        builder.Services.RemoveAll<IProjectTenantContextAccessor>();
        builder.Services.AddSingleton<IProjectTenantContextAccessor>(new FixedProjectTenantContext(tenantId, principalId));
        builder.Services.RemoveAll<IProjectConversationResolutionDirectory>();
        builder.Services.AddSingleton<IProjectConversationResolutionDirectory>(new StubConversationResolutionDirectory(metadata));
        builder.Services.RemoveAll<IProjectListReadModel>();
        builder.Services.AddSingleton<IProjectListReadModel>(new StubProjectListReadModel(rows, listThrows));

        InMemoryProjectDetailReadModel details = new();
        foreach (ProjectListItem row in detailRows ?? rows)
        {
            details.Project(row.TenantId, new ProjectCreated(row.TenantId, row.ProjectId,
                row.Name, null, null, row.Lifecycle, PrincipalA, "create", "task", "create", "create", DateTimeOffset.UtcNow));
            if (seedFolder) details.Project(row.TenantId, new ProjectFolderSet(row.TenantId, row.ProjectId,
                "folder-" + row.ProjectId, new ProjectFolderMetadata("Folder"), PrincipalA, "folder", "task", "folder", "folder", DateTimeOffset.UtcNow));
        }
        IProjectDetailReadModel detailReadModel = details;
        if (detailOverride is not null)
        {
            detailReadModel = new CutoverReviewDetailReadModel(async (tenant, id, token) =>
                await details.GetAsync(tenant, id, token).ConfigureAwait(false) is { } detail ? detailOverride(detail) : null);
        }
        builder.Services.RemoveAll<IProjectDetailReadModel>();
        builder.Services.AddSingleton(detailReadModel);
        WebApplication app = builder.Build();
        if (seedTenantAccess && !string.IsNullOrWhiteSpace(tenantId) && !string.IsNullOrWhiteSpace(principalId))
        {
            ProjectTenantAccessProjection projection = new()
            {
                TenantId = tenantId,
                Enabled = true,
                Watermark = 1,
                ProjectionWatermark = $"{tenantId}:1",
                LastEventTimestamp = DateTimeOffset.UtcNow,
            };
            projection.Principals[principalId] = new ProjectTenantPrincipalEvidence(principalId, "TenantOwner");
            await app.Services.GetRequiredService<IProjectTenantAccessProjectionStore>().SaveAsync(projection, TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        app.MapProjectsServerEndpoints();
        await app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        return app;
    }

    private static async Task StopAsync(WebApplication app)
    {
        await app.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        await app.DisposeAsync().ConfigureAwait(true);
    }

    private sealed class FixedProjectTenantContext(string? tenantId, string? principalId) : IProjectTenantContextAccessor
    {
        public string? AuthoritativeTenantId { get; } = tenantId;

        public string? PrincipalId { get; } = principalId;

        public EventStoreClaimTransformEvidence GetClaimTransformEvidence(string actionToken)
            => string.IsNullOrWhiteSpace(AuthoritativeTenantId) || string.IsNullOrWhiteSpace(PrincipalId)
                ? EventStoreClaimTransformEvidence.Missing()
                : EventStoreClaimTransformEvidence.Allowed(
                    AuthoritativeTenantId,
                    PrincipalId,
                    [
                        ProjectAuthorizationGate.ListProjectsAction,
                        ProjectAuthorizationGate.ReadProjectAction,
                    ]);
    }

    private sealed class StubConversationResolutionDirectory(ConversationResolutionMetadata metadata) : IProjectConversationResolutionDirectory
    {
        public Task<ConversationResolutionMetadata> ReadConversationMetadataAsync(
            ConversationId conversationId,
            ConversationTenantId tenantId,
            CallerPrincipalId caller,
            string correlationId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(metadata);
    }

    private sealed class StubProjectListReadModel(IReadOnlyList<ProjectListItem> rows, bool throws) : IProjectListReadModel
    {
        private int _reads;

        public int Reads => Volatile.Read(ref _reads);

        public Task<IReadOnlyList<ProjectListItem>> ListAsync(
            string authoritativeTenantId,
            ProjectLifecycle? lifecycleFilter,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _reads);
            return throws
                ? Task.FromException<IReadOnlyList<ProjectListItem>>(new InvalidOperationException("list read model unavailable"))
                : Task.FromResult(rows);
        }
    }
}
