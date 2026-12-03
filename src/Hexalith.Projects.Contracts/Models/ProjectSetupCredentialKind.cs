namespace Hexalith.Projects.Contracts.Models;

using System.Text.Json.Serialization;

/// <summary>The non-secret kind of credential that admitted a Setup task.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ProjectSetupCredentialKind>))]
public enum ProjectSetupCredentialKind
{
    /// <summary>A Project User authenticated interactively.</summary>
    Interactive = 1,

    /// <summary>A Service/Workflow Caller with task-bounded delegation from the original Project User.</summary>
    Delegated = 2,
}
