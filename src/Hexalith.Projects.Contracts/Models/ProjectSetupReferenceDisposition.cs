namespace Hexalith.Projects.Contracts.Models;

using System.Text.Json.Serialization;

/// <summary>The allowed Setup dispositions for existing Context References.</summary>
[JsonConverter(typeof(ProjectSetupReferenceDispositionJsonConverter))]
public enum ProjectSetupReferenceDisposition
{
    /// <summary>Allows the reference when it independently passes all evidence checks.</summary>
    Include = 1,

    /// <summary>Removes the reference from future snapshots.</summary>
    Exclude = 2,

    /// <summary>Allows the reference and requires verified evidence for snapshot admission.</summary>
    Required = 3,
}
