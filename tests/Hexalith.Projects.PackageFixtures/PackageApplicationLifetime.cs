namespace Hexalith.Projects.PackageFixtures;

using Microsoft.Extensions.Hosting;

/// <summary>Leaves process signals and the in-process AppHost lifetime under the package fixture driver's custody.</summary>
internal sealed class PackageApplicationLifetime : IHostLifetime
{
    /// <inheritdoc/>
    public Task WaitForStartAsync(CancellationToken cancellationToken)
        => cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
