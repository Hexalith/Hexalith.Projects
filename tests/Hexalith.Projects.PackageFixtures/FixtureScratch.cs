namespace Hexalith.Projects.PackageFixtures;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Owns private ephemeral files and exact container identities through every outcome.</summary>
internal sealed class FixtureScratch : IAsyncDisposable
{
    private const string ControlPlaneOwnerLabel = "hexalith.supported-reads";
    private const string ControlPlaneInspect = """
        {"id":{{json .Id}},"name":{{json .Name}},"owner":{{json (index .Config.Labels "hexalith.supported-reads")}},"persistent":{{json (index .Config.Labels "com.microsoft.developer.usvc-dev.persistent")}},"mounts":{{json .Mounts}}}
        """;
    private readonly List<string> _containers = [];
    private readonly Func<string[], CancellationToken, Task<string>> _docker;

    internal FixtureScratch(bool actualOwners, Func<string[], CancellationToken, Task<string>>? docker = null)
    {
        string root = Environment.GetEnvironmentVariable("TMPDIR") ?? Path.GetTempPath();
        Directory = Path.Combine(root, "projects-fixtures-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12)));
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Package fixtures require Linux.");
        System.IO.Directory.CreateDirectory(Directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Isolation = (actualOwners ? "reads-" : "fixtures-") + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
        _docker = docker ?? ((arguments, cancellationToken) => FixtureProcess.RunAsync("docker", arguments, Directory, cancellationToken));
    }

    internal string Directory { get; }

    internal string Isolation { get; }

    internal string File(string name) => Path.Combine(Directory, name);

    internal async Task WriteAsync(string name, string value, CancellationToken cancellationToken)
    {
        FileStreamOptions options = new()
        {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using FileStream stream = new(File(name), options);
        using StreamWriter writer = new(stream);
        await writer.WriteAsync(value.AsMemory(), cancellationToken).ConfigureAwait(false);
    }

    internal async Task<string> ContainerAsync(string name, IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        string cidfile = File(name + ".cid");
        string id;
        try
        {
            id = await _docker(new[] { "create", "--cidfile", cidfile,
                "--name", Isolation + "-" + name, "--label", "hexalith.projects-package-fixtures=" + Isolation }
                .Concat(arguments).ToArray(), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // docker can create the resource before a process cancellation. Custody starts at the cidfile.
            if (System.IO.File.Exists(cidfile))
            {
                string recorded = (await System.IO.File.ReadAllTextAsync(cidfile, CancellationToken.None).ConfigureAwait(false)).Trim();
                if (System.Text.RegularExpressions.Regex.IsMatch(recorded, "^[0-9a-f]{64}$")) _containers.Add(recorded);
            }
        }
        if (!_containers.Contains(id, StringComparer.Ordinal))
            throw new InvalidOperationException("Private fixture container custody is unproven.");
        await _docker(["start", id], cancellationToken).ConfigureAwait(false);
        return id;
    }

    internal async Task<int> OwnedPublishedPortAsync(string id, string containerPort, CancellationToken cancellationToken)
    {
        if (!_containers.Contains(id, StringComparer.Ordinal))
            throw new InvalidOperationException("Published binding requires an exactly owned container.");
        string ownership = await _docker(["inspect", "--format", "{{json .Config.Labels}}", id], cancellationToken).ConfigureAwait(false);
        using JsonDocument labels = JsonDocument.Parse(ownership);
        if (labels.RootElement.GetProperty("hexalith.projects-package-fixtures").GetString() != Isolation)
            throw new InvalidOperationException("Published binding container ownership changed.");
        string binding = await _docker(["inspect", "--format", "{{json .NetworkSettings.Ports}}", id], cancellationToken).ConfigureAwait(false);
        return PublishedPort(binding, containerPort);
    }

    internal static int PublishedPort(string binding, string containerPort)
    {
        using JsonDocument document = JsonDocument.Parse(binding);
        if (!document.RootElement.TryGetProperty(containerPort, out JsonElement ports)
            || ports.ValueKind != JsonValueKind.Array || ports.GetArrayLength() != 1
            || ports[0].GetProperty("HostIp").GetString() != "127.0.0.1"
            || !int.TryParse(ports[0].GetProperty("HostPort").GetString(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int port) || port is < 1024 or > 65535)
            throw new InvalidOperationException("Published binding must be one exact assigned loopback port.");
        return port;
    }

    public async ValueTask DisposeAsync()
    {
        List<Exception> failures = [];
        try { await RemoveAppHostControlPlaneAsync().ConfigureAwait(false); }
        catch (Exception failure) { failures.Add(failure); }
        foreach (string id in Enumerable.Reverse(_containers))
        {
            try
            {
                using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
                string value = await _docker(["inspect", "--format", "{{json .Config.Labels}}", id], timeout.Token).ConfigureAwait(false);
                using JsonDocument labels = JsonDocument.Parse(value);
                if (labels.RootElement.GetProperty("hexalith.projects-package-fixtures").GetString() != Isolation)
                    throw new InvalidOperationException("Container ownership changed; exact fixture cleanup refused.");
                await _docker(["rm", "--force", "--volumes", id], timeout.Token).ConfigureAwait(false);
                string remaining = await _docker(["ps", "--all", "--no-trunc", "--format", "{{.ID}}"], timeout.Token).ConfigureAwait(false);
                if (remaining.Split('\n').Contains(id, StringComparer.Ordinal))
                    throw new InvalidOperationException("Fixture container cleanup did not remove the owned resource.");
            }
            catch (Exception failure) { failures.Add(failure); }
        }
        try { System.IO.Directory.Delete(Directory, recursive: true); }
        catch (Exception failure) { failures.Add(failure); }
        if (failures.Count != 0) throw new AggregateException("Package fixture cleanup failed.", failures);
    }

    private async Task RemoveAppHostControlPlaneAsync()
    {
        // The AppHost is already stopped and disposed here. Aspire can leave stopped session containers.
        string receipt = File("mtls-plane.json");
        if (!System.IO.File.Exists(receipt)) return;
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
        using JsonDocument plane = JsonDocument.Parse(await System.IO.File.ReadAllBytesAsync(receipt, timeout.Token).ConfigureAwait(false));
        string certificateDirectory = plane.RootElement.GetProperty("certificateDirectory").GetString()!;
        if (plane.RootElement.GetProperty("isolationId").GetString() != Isolation
            || !Path.IsPathFullyQualified(certificateDirectory) || Path.GetFullPath(certificateDirectory) != certificateDirectory
            || Path.GetDirectoryName(certificateDirectory) != File("mtls"))
            throw new InvalidOperationException("The AppHost control-plane receipt is outside this fixture.");

        async Task<string[]> ListAsync() => (await _docker(["ps", "--all", "--no-trunc", "--filter",
            "label=" + ControlPlaneOwnerLabel + "=" + Isolation, "--format", "{{.ID}}"], timeout.Token).ConfigureAwait(false))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (string id in await ListAsync().ConfigureAwait(false))
        {
            if (!Regex.IsMatch(id, "^[0-9a-f]{64}$", RegexOptions.CultureInvariant))
                throw new InvalidOperationException("The AppHost container listing did not return a full Docker ID.");
            string value;
            try { value = await _docker(["inspect", "--type", "container", "--format", ControlPlaneInspect, id], timeout.Token).ConfigureAwait(false); }
            catch (InvalidOperationException)
            {
                if (!(await ListAsync().ConfigureAwait(false)).Contains(id, StringComparer.Ordinal)) continue;
                throw;
            }
            using JsonDocument descriptor = JsonDocument.Parse(value);
            JsonElement item = descriptor.RootElement;
            string name = item.GetProperty("name").GetString()!;
            if (item.GetProperty("id").GetString() != id || item.GetProperty("owner").GetString() != Isolation
                || item.GetProperty("persistent").GetString() != "false"
                || !Regex.IsMatch(name, "^/dapr-(sentry|placement-mtls|scheduler-mtls)-[a-z0-9]+$", RegexOptions.CultureInvariant)
                || !item.GetProperty("mounts").EnumerateArray().Any(mount => mount.GetProperty("Type").GetString() == "bind"
                    && mount.GetProperty("Source").GetString() == certificateDirectory
                    && mount.GetProperty("Destination").GetString() == "/var/run/dapr/credentials"))
                throw new InvalidOperationException("AppHost container custody or session lifetime is unproven; removal refused.");

            try { await _docker(["rm", "--force", "--volumes", id], timeout.Token).ConfigureAwait(false); }
            catch (InvalidOperationException)
            {
                if ((await ListAsync().ConfigureAwait(false)).Contains(id, StringComparer.Ordinal)) throw;
            }
        }
        if ((await ListAsync().ConfigureAwait(false)).Length != 0)
            throw new InvalidOperationException("The AppHost control-plane cleanup did not remove the owned resources.");
    }
}
