#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Admission;

using Hexalith.Projects.Contracts.Models;

/// <summary>The untrusted task body. Caller, Tenant, and credential kind are not body fields.</summary>
/// <param name="ProjectId">Opaque Project identity.</param>
/// <param name="ExpectedProjectVersion">Required pre-commit stream version.</param>
/// <param name="Setup">The new Setup values.</param>
/// <param name="MetadataClassification">Optional supplied class from the closed vocabulary.</param>
internal sealed record ProjectSetupUpdateRequest(
    string ProjectId, long ExpectedProjectVersion, ProjectSetup Setup, string? MetadataClassification);
#endif
