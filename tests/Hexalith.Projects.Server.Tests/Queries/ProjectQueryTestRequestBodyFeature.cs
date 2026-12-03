namespace Hexalith.Projects.Server.Tests.Queries;

using Microsoft.AspNetCore.Http.Features;

/// <summary>Marks an in-memory SDK endpoint request as carrying a body without an HTTP listener.</summary>
internal sealed class ProjectQueryTestRequestBodyFeature : IHttpRequestBodyDetectionFeature
{
    /// <inheritdoc/>
    public bool CanHaveBody => true;
}
