namespace Hexalith.Projects.Integration.Tests;

using System.Text.Json;

using Hexalith.Projects.PackageFixtures;

using Shouldly;

using Xunit;

/// <summary>Checks exact custody before removing an AppHost container left behind after stop.</summary>
public sealed class PackageAppHostContainerCleanupTests
{
    /// <summary>Only a nonpersistent control-plane container with this fixture's mount and identity can be removed.</summary>
    [Theory]
    [InlineData("owned", true)]
    [InlineData("keep", false)]
    [InlineData("foreign-owner", false)]
    [InlineData("foreign-mount", false)]
    [InlineData("foreign-role", false)]
    public async Task RemovalRequiresTheExactOwnedSessionContainer(string scenario, bool shouldRemove)
    {
        const string id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        const string foreignId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        List<string[]> commands = [];
        bool removed = false;
        FixtureScratch? scratch = null;
        string certificates = string.Empty;
        scratch = new FixtureScratch(actualOwners: true, Docker);
        certificates = scratch.File("mtls/dapr-credentials-private");
        await scratch.WriteAsync("mtls-plane.json", JsonSerializer.Serialize(new
        {
            isolationId = scratch.Isolation,
            certificateDirectory = certificates,
        }), TestContext.Current.CancellationToken).ConfigureAwait(true);

        if (shouldRemove)
            await scratch.DisposeAsync().ConfigureAwait(true);
        else
            (await Should.ThrowAsync<AggregateException>(() => scratch.DisposeAsync().AsTask()).ConfigureAwait(true))
                .InnerExceptions.Single().Message.ShouldContain("removal refused");
        removed.ShouldBe(shouldRemove);
        commands.Any(command => command.Contains(foreignId, StringComparer.Ordinal)).ShouldBeFalse();
        commands.First().ShouldContain("label=hexalith.supported-reads=" + scratch.Isolation);
        Directory.Exists(scratch.Directory).ShouldBeFalse();

        Task<string> Docker(string[] command, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            commands.Add(command);
            return Task.FromResult(command[0] switch
            {
                "ps" => removed ? string.Empty : id,
                "inspect" => JsonSerializer.Serialize(new
                {
                    id,
                    name = scenario == "foreign-role" ? "/redis-kept" : "/dapr-scheduler-mtls-control",
                    owner = scenario == "foreign-owner" ? "another-fixture" : scratch!.Isolation,
                    persistent = scenario == "keep" ? "true" : "false",
                    mounts = new[] { new { Type = "bind", Source = scenario == "foreign-mount" ? "/other/credentials" : certificates, Destination = "/var/run/dapr/credentials" } },
                }),
                "rm" when command.SequenceEqual(["rm", "--force", "--volumes", id]) => (removed = true).ToString(),
                _ => throw new InvalidOperationException("unexpected Docker command"),
            });
        }
    }
}
