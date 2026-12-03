namespace Hexalith.Projects.Contracts.Models;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Uses the closed lower camel-case disposition names and rejects ordinal input.</summary>
public sealed class ProjectSetupReferenceDispositionJsonConverter()
    : JsonStringEnumConverter<ProjectSetupReferenceDisposition>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
{
}
