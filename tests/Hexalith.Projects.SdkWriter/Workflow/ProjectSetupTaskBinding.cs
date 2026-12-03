#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using Hexalith.Projects.Contracts.Models;

/// <summary>Private task intent. Never used as a receipt or returned on a task or audit surface.</summary>
/// <param name="Target">The original actor, Tenant, and target binding.</param>
/// <param name="Setup">Normalized descriptive Setup needed by a later worker.</param>
/// <param name="CredentialKind">The original admitting credential kind, with no credential material.</param>
/// <param name="MetadataClassification">The validated supplied classification, if any.</param>
internal sealed record ProjectSetupTaskBinding(
    ProjectSetupTaskTarget Target, ProjectSetup Setup, ProjectSetupCredentialKind CredentialKind, string? MetadataClassification);
#endif
