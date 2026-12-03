namespace Hexalith.Projects.Contracts.Models;

using System.Text.Json.Serialization;

/// <summary>A policy rule for an existing Project Context Reference. It does not establish a link or grant.</summary>
/// <param name="Kind">The owner-backed reference kind.</param>
/// <param name="ReferenceId">The opaque identity of an existing reference of that kind.</param>
/// <param name="Disposition">The filtering or required-evidence behavior for this reference.</param>
public sealed record ProjectSetupReferenceRule(
    [property: JsonRequired] ProjectContextSourceKind Kind,
    [property: JsonRequired] string ReferenceId,
    [property: JsonRequired] ProjectSetupReferenceDisposition Disposition);
