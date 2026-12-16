#if HEXALITH_SOURCE_FIXTURE
namespace Hexalith.Projects.Server.Tests.Queries;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.Projects.Client;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Server.Queries;
using Shouldly;
using Xunit;

public sealed partial class SupportedProjectGatewayHttpTests
{
    /// <summary>Enumerates the seven retained operations.</summary>
    public static IEnumerable<TheoryDataRow<string>> CutoverLegacyOperations()
        => ProjectReadCutoverGate.Operations.Select(operation => new TheoryDataRow<string>(operation));

    /// <summary>Validates one retained security slice independently of the comparison and Web.</summary>
    [Theory]
    [MemberData(nameof(CutoverLegacyOperations))]
    public Task CutoverLegacySecurity(string operation)
        => RunLegacySliceAsync(operation, "legacy-security", null);

    /// <summary>Exercises one retained operation after a separate Web process selected rollback.</summary>
    [Theory]
    [MemberData(nameof(CutoverLegacyOperations))]
    public Task CutoverRetainedRollbackDrill(string operation)
    {
        string? packet = Environment.GetEnvironmentVariable("PROJECTS_CUTOVER_PACKET");
        string? webObservation = Environment.GetEnvironmentVariable("PROJECTS_CUTOVER_WEB_OBSERVATION");
        Assert.SkipUnless(packet is not null || webObservation is not null, "Requires an explicit packet-bound rollback invocation.");
        Assert.True(!string.IsNullOrWhiteSpace(packet) && !string.IsNullOrWhiteSpace(webObservation), "Requires both rollback inputs.");
        string digest = ValidateRollbackObservation(packet!, webObservation!);
        return RunLegacySliceAsync(operation, "rollback-drill", digest);
    }

    private static Task RunLegacySliceAsync(string operation, string scenario, string? digest)
        => WithCutoverFixtureAsync((gateway, projects, folders, conversations, routes, heads, tenant, replayTenant, now, history, http) =>
            ObserveCutoverCellAsync(gateway, projects, folders, conversations, routes, heads, tenant, replayTenant, now, history, http, operation, scenario, digest));

    private static string ValidateRollbackObservation(string packet, string webObservation)
    {
        byte[] packetBytes = File.ReadAllBytes(packet);
        string digest = Convert.ToHexStringLower(SHA256.HashData(packetBytes));
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(webObservation));
        JsonElement observation = document.RootElement;
        Assert.True(observation.GetProperty("kind").GetString() == "actual-web-startup"
            && observation.GetProperty("requestedMode").GetString() == "LegacyRollback"
            && observation.GetProperty("selectedMode").GetString() == "LegacyRollback"
            && observation.GetProperty("refusalReason").ValueKind == JsonValueKind.Null
            && observation.GetProperty("configuredSha256").GetString() == digest
            && observation.GetProperty("packetSha256").GetString() == digest,
            "The Web observation must show explicit LegacyRollback with the supplied packet digest.");
        using JsonDocument evidence = JsonDocument.Parse(packetBytes);
        JsonElement candidate = evidence.RootElement;
        using FileStream assembly = File.OpenRead(typeof(SupportedProjectGatewayHttpTests).Assembly.Location);
        Assert.True(observation.GetProperty("sourceRevision").GetString() == candidate.GetProperty("sourceRevision").GetString()
            && observation.GetProperty("contractHash").GetString() == candidate.GetProperty("contractHash").GetString()
            && observation.GetProperty("webAssemblySha256").GetString()
                == candidate.GetProperty("dependencyFingerprints").GetProperty("Hexalith.Projects.UI").GetString()
            && Convert.ToHexStringLower(SHA256.HashData(assembly)) == candidate.GetProperty("execution").GetProperty("nativeRuns")
                .GetProperty("legacy-security").GetProperty("assemblySha256").GetString(),
            "The Web and retained drill must use the packet’s bound candidate assemblies.");
        return digest;
    }

    private static async Task WriteCutoverObservationAsync(string name, object value)
    {
        string? output = Environment.GetEnvironmentVariable("PROJECTS_CUTOVER_OBSERVATIONS");
        if (string.IsNullOrWhiteSpace(output)) return;
        string path = Path.Combine(output, name + ".json");
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await using var lifetime = file.ConfigureAwait(false);
        await JsonSerializer.SerializeAsync(file, value, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true },
            TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task ObserveLegacySliceAsync(string operation, string scenario, string? rollbackDigest, string route, string correlation,
        string tenant, DateTimeOffset now, HttpClient legacy, IReadOnlyDictionary<string, ProjectionRequest> histories,
        Hexalith.Projects.Authorization.TenantAccessAuthorizer tenantAuthorizer, IReadModelStore store, ProjectMcpCliReadStore observedStore,
        Func<Task<Dictionary<string, string>>> snapshot, Func<string[]> unexpectedWrites, Func<Task<bool>> missingTargetAbsent,
        Func<Task<(bool Passed, object Evidence)>>? verifySetupMembership)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        Dictionary<string, string> before = await snapshot().ConfigureAwait(false);
        var authority = await tenantAuthorizer.AuthorizeDiagnosticReadAsync(new(tenant, "actor-1", null), token).ConfigureAwait(false);
        bool currentAuthority = authority.IsAllowed && authority.FreshnessStatus == Hexalith.Projects.Authorization.TenantProjectionFreshnessStatus.Fresh;
        using HttpResponseMessage response = await legacy.GetAsync(route, token).ConfigureAwait(false);
        string raw = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        bool safeMetadata = response.StatusCode == HttpStatusCode.OK && HasCorrelation(response)
            && !raw.Contains("private-native-", StringComparison.Ordinal)
            && ValidateLegacySuccess(operation, response, MatrixPayload(raw, false), histories, now);
        bool durableInspection = true;
        if (operation is "list" or "open")
        {
            string[] auditKeys = observedStore.Writes.Keys.Where(key => key.StartsWith("projects:read-audit:v1:", StringComparison.Ordinal)).ToArray();
            durableInspection = auditKeys.Length == 1;
            if (auditKeys is [string key])
            {
                var audit = await store.GetAsync<ProjectReadAuditRecord>("statestore", key, token).ConfigureAwait(false);
                durableInspection &= audit.Value is { Outcome: "Inspection" } && audit.ETag is { Length: > 0 }
                    && audit.Value.RecordedAt == now && key == "projects:read-audit:v1:" + audit.Value.RequestSurrogate
                    && audit.Value.ProjectCount == (operation == "list" ? histories.Count : 1)
                    && audit.Value.FieldClass == (operation == "list" ? "ProjectName" : "ProjectNameDescriptionSetupReferenceLabels");
            }
        }
        safeMetadata &= durableInspection;
        currentAuthority &= response.StatusCode == HttpStatusCode.OK;

        string missingRoute = LegacyMissingRoute(operation, route);
        using HttpResponseMessage admittedMissing = await legacy.GetAsync(missingRoute, token).ConfigureAwait(false);
        JsonElement admittedMissingBody = MatrixPayload(await admittedMissing.Content.ReadAsStringAsync(token).ConfigureAwait(false), false);
        bool admittedMissingProof = HasCorrelation(admittedMissing)
            && ValidateLegacyMissingTarget(operation, admittedMissing.StatusCode, admittedMissingBody, histories, correlation);
        object? setupMembership = null;
        if (verifySetupMembership is not null)
        {
            var membership = await verifySetupMembership().ConfigureAwait(false);
            setupMembership = membership.Evidence;
            currentAuthority &= membership.Passed;
        }

        legacy.DefaultRequestHeaders.Authorization = new("Bearer", HumanToken(tenant, inspection: true, actorId: "denied-actor", projectRole: "TenantProjectAdministrator"));
        using HttpResponseMessage denied = await legacy.GetAsync(route, token).ConfigureAwait(false);
        using HttpResponseMessage absent = await legacy.GetAsync(missingRoute, token).ConfigureAwait(false);
        JsonElement deniedBody = MatrixPayload(await denied.Content.ReadAsStringAsync(token).ConfigureAwait(false), false);
        JsonElement absentBody = MatrixPayload(await absent.Content.ReadAsStringAsync(token).ConfigureAwait(false), false);
        bool sourceAbsent = await missingTargetAbsent().ConfigureAwait(false);
        bool safeDenial = sourceAbsent && admittedMissingProof && denied.StatusCode == HttpStatusCode.NotFound && absent.StatusCode == HttpStatusCode.NotFound
            && HasCorrelation(denied) && HasCorrelation(absent)
            && IsRetainedDenial(Read<MatrixLegacyError>(deniedBody), correlation) && JsonElement.DeepEquals(deniedBody, absentBody)
            && ObservableHeaders(denied).SequenceEqual(ObservableHeaders(absent));
        string[] writes = unexpectedWrites();
        Dictionary<string, string> after = await snapshot().ConfigureAwait(false);
        bool noDomainWrites = writes.Length == 0 && before.OrderBy(item => item.Key).SequenceEqual(after.OrderBy(item => item.Key));
        bool passed = currentAuthority && safeMetadata && safeDenial && noDomainWrites;
        await WriteCutoverObservationAsync($"{scenario}-{operation}", new
        {
            operation, executed = true, passed, currentAuthority, safeMetadata, safeDenial, noDomainWrites, correlationId = correlation,
            status = (int)response.StatusCode, deniedStatus = (int)denied.StatusCode, absentStatus = (int)absent.StatusCode,
            packetSha256 = rollbackDigest, durableInspection, sourceAbsent, admittedMissingProof,
            admittedMissingStatus = (int)admittedMissing.StatusCode, setupMembership, domainBytesAndEtagsBefore = before, domainBytesAndEtagsAfter = after,
        }).ConfigureAwait(false);
        passed.ShouldBeTrue($"{operation} retained authority={currentAuthority}, metadata={safeMetadata}, denial={safeDenial}, persisted read-only={noDomainWrites}.");

        bool HasCorrelation(HttpResponseMessage message)
            => message.Headers.TryGetValues("X-Correlation-Id", out IEnumerable<string>? values) && values.SequenceEqual([correlation]);
    }

    private static IEnumerable<(string Name, string Value)> ObservableHeaders(HttpResponseMessage response)
        => response.Headers.NonValidated.Concat(response.Content.Headers.NonValidated)
            .Where(item => !item.Key.Equals("Date", StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .SelectMany(item => item.Value.Select(value => (item.Key.ToLowerInvariant(), value)));

    private static string LegacyMissingRoute(string operation, string route)
        => operation switch
        {
            "list" => route + "&lifecycle=archived",
            "resolve-conversation" => route.Replace("bound-conversation", "missing-conversation", StringComparison.Ordinal),
            "resolve-attachments" => route.Replace("folder-project-a", "missing-folder", StringComparison.Ordinal),
            _ => route.Replace("project-a", "missing-project", StringComparison.Ordinal),
        };

    private static bool ValidateLegacyMissingTarget(string operation, HttpStatusCode status, JsonElement body,
        IReadOnlyDictionary<string, ProjectionRequest> histories, string correlation)
    {
        switch (operation)
        {
            case "list":
                if (status != HttpStatusCode.OK) return false;
                MatrixLegacyList list = Read<MatrixLegacyList>(body);
                return list.Items.Count == 0 && LegacyListSource(list, histories);
            case "resolve-attachments":
                return status == HttpStatusCode.OK && Read<ProjectResolution>(body) is
                    { Result: ResolutionResult.NoMatch, Candidates.Count: 0, Excluded.Count: 0 };
            default:
                return status == HttpStatusCode.NotFound && IsRetainedDenial(Read<MatrixLegacyError>(body), correlation);
        }
    }

    private static JsonElement RetainedUnavailableBody(string correlation)
        => JsonSerializer.SerializeToElement(new
        {
            type = "https://hexalith.dev/errors/projects/read_model_unavailable", title = "Read model unavailable", status = 503,
            category = "read_model_unavailable", code = "read_model_unavailable", message = "The read model is temporarily unavailable.",
            correlationId = correlation, retryable = true, clientAction = "retry", details = new { visibility = "metadata_only" },
        });

    private static bool IsRetainedDenial(MatrixLegacyError error, string correlation)
        => error is { Status: 404, Code: "resource_unavailable", Category: "tenant_access_denied", Retryable: false, ClientAction: "no_action",
            Type: "https://hexalith.dev/errors/projects/resource_unavailable", Title: "Access unavailable", Message: "The requested resource is unavailable.",
            Details.Visibility: "redacted" } && error.CorrelationId == correlation;

    private static bool ValidateLegacySuccess(string operation, HttpResponseMessage response, JsonElement body,
        IReadOnlyDictionary<string, ProjectionRequest> histories, DateTimeOffset now)
    {
        switch (operation)
        {
            case "list":
                MatrixLegacyList list = Read<MatrixLegacyList>(body);
                return list.Items.Select(row => row.ProjectId).SequenceEqual(histories.Keys.Order(StringComparer.Ordinal))
                    && LegacyListSource(list, histories);
            case "open":
                MatrixLegacyOpen detail = Read<MatrixLegacyOpen>(body);
                return detail.ProjectId == "project-a" && LegacyOpenSource(detail, histories);
            case "conversation-start":
                ConversationStartSetup setup = Read<ConversationStartSetup>(body);
                long globalPosition = histories["project-a"].Events.Max(item => item.GlobalPosition);
                return setup.ProjectId == "project-a" && setup.ObservedAt == now && setup.Freshness == ProjectContextFreshness.Stale
                    && setup.Lifecycle == ProjectLifecycle.Active && setup.LinkedSourcePolicy == LinkedSourcePolicy.None
                    && setup.Goals.Count == 0 && setup.UserInstructions.Count == 0 && setup.ExcludedSourceKinds.Count == 0
                    && setup.PreferredSourceKinds.SequenceEqual([ProjectContextSourceKind.Conversation])
                    && response.Headers.TryGetValues("X-Hexalith-Freshness", out var freshness) && freshness.SequenceEqual(["Stale"])
                    && response.Headers.TryGetValues("X-Hexalith-Projection-Watermark", out var watermark)
                    && watermark.SequenceEqual([globalPosition.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
            case "context":
            case "explain":
                ProjectContext context = operation == "context" ? Read<ProjectContext>(body) : Read<ProjectContextExplanation>(body).Context;
                return context.ProjectId == "project-a" && context.ObservedAt == now
                    && context.Freshness == ProjectContextFreshness.Fresh && context.AssemblyOutcome == ProjectContextAssemblyOutcome.Assembled
                    && context.Setup?.ReferencePolicy is null && context.ProjectFolder?.DisplayName is null
                    && context.Conversations.Concat(context.FileReferences).Concat(context.MemoryReferences).All(row => row.DisplayName is null);
            default:
                ProjectResolution resolution = Read<ProjectResolution>(body);
                return resolution.ObservedAt == now && resolution.Excluded.Count == 0
                    && resolution.Candidates.Count > 0 && resolution.Candidates.All(row => row.DisplayName is null && histories.ContainsKey(row.ProjectId));
        }
    }
}
#endif
