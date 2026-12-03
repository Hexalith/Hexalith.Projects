#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Admission;

using Hexalith.Projects.Contracts.Models;

/// <summary>Trusted ingress binding from the verified interactive session or scoped delegation, never deserialized from a request.</summary>
/// <param name="TenantId">The authoritative Tenant of the actor session.</param>
/// <param name="OriginalActorId">The original Project User, never the workload principal.</param>
/// <param name="CredentialKind">The verified credential kind.</param>
public sealed record VerifiedProjectSetupCaller(string TenantId, string OriginalActorId, ProjectSetupCredentialKind CredentialKind);
#endif
