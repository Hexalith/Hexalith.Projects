namespace Hexalith.Projects.Server.Tests.Projections.ProjectReads;

using Hexalith.EventStore.Client.Routing;
using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.Projects.Contracts.Routing;

/// <summary>Commits the Projects route catalog bounded to a restricted set of declared POST auxiliary grants.</summary>
/// <param name="declaredPostMethods">The normalized POST methods granted to the restricted receiver.</param>
/// <param name="capabilities">The installed named projection capabilities for the Projects receiver.</param>
internal sealed class RestrictedCatalogFixtureAuthority(
    IReadOnlyCollection<string> declaredPostMethods,
    Func<IReadOnlyList<RouteCatalogProjectionCapability>> capabilities) : IRouteCatalogAuthority
{
    private readonly Lazy<CommittedRouteCatalogSnapshot> _snapshot = new(() => CreateSnapshot(declaredPostMethods, capabilities()));

    /// <inheritdoc/>
    public Task<RouteCatalogDispatchLease> AcquireAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new RouteCatalogDispatchLease(_snapshot.Value, static () => Task.CompletedTask));
    }

    /// <inheritdoc/>
    public Task<RouteCatalogGenerationReadback> ReadbackAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CommittedRouteCatalogSnapshot snapshot = _snapshot.Value;
        RouteCatalogEnvelope envelope = snapshot.Envelope;
        return Task.FromResult(new RouteCatalogGenerationReadback(
            snapshot.Epoch,
            envelope.Generation,
            snapshot.RootDigest,
            envelope.RouteFacetDigest,
            envelope.IdempotencyFacetDigest,
            envelope.Profile,
            [],
            true));
    }

    /// <inheritdoc/>
    public Task PrepareAsync(RouteCatalogActivation candidate, CancellationToken cancellationToken = default)
        => Task.FromException(Immutable());

    /// <inheritdoc/>
    public Task<RouteCatalogHostAttestation> ReadyAsync(string attemptId, CancellationToken cancellationToken = default)
        => Task.FromException<RouteCatalogHostAttestation>(Immutable());

    /// <inheritdoc/>
    public Task CommitAsync(string attemptId, CancellationToken cancellationToken = default)
        => Task.FromException(Immutable());

    /// <inheritdoc/>
    public Task RollbackAsync(RouteCatalogRollbackRequest request, CancellationToken cancellationToken = default)
        => Task.FromException(Immutable());

    /// <inheritdoc/>
    public Task ReconcileAsync(RouteCatalogQuiescenceRequest request, CancellationToken cancellationToken = default)
        => Task.FromException(Immutable());

    private static CommittedRouteCatalogSnapshot CreateSnapshot(
        IReadOnlyCollection<string> declaredPostMethods,
        IReadOnlyList<RouteCatalogProjectionCapability> projectionCapabilities)
    {
        IReadOnlyList<RouteContractDeclaration> declarations = CompiledRouteCatalogDeclarations.Read([typeof(ProjectsRuntimeCatalogDeclarations).Assembly]);
        IReadOnlyList<RouteOperationContract> operations = CompiledRouteCatalogDeclarations.ReadOperations([typeof(ProjectsRuntimeCatalogDeclarations).Assembly]);
        RouteCatalogEntry[] bindings = declarations.Select(route => new RouteCatalogEntry(
            route.RouteId,
            1,
            RouteCatalogCodec.ComputeDeclarationDigest(route),
            "projects",
            ProjectsRuntimeCatalogDeclarations.ReceiverMethods[route.RouteId],
            "v1",
            route.CredentialKind,
            route.Operation,
            false,
            "*",
            operations.Single(operation => operation.RouteId == route.RouteId).Digest)).ToArray();
        var policies = ProjectsRuntimeCatalogDeclarations.Commands
            .Select(command => DevelopmentIdempotencyBindings.Bind(command, 1))
            .ToArray();
        RouteCatalogEnvelope envelope = RouteCatalogCodec.Seal(new RouteCatalogEnvelope(
            3, 1, "Development", false, declarations, bindings, policies, string.Empty, string.Empty, operations, []));
        HashSet<string> allowed = declaredPostMethods
            .Select(static method => method.TrimStart('/'))
            .ToHashSet(StringComparer.Ordinal);
        RouteCatalogAuxiliaryOperation[] auxiliary = EventStoreDomainServiceRoutes.Operational
            .Where(route => allowed.Contains(route.Route.TrimStart('/')))
            .Select(route => new RouteCatalogAuxiliaryOperation(
                "projects",
                route.Route.TrimStart('/'),
                route.Operation,
                "projects"))
            .ToArray();
        return new CommittedRouteCatalogSnapshot(
            RouteCatalogCodec.Encode(envelope),
            RouteCatalogCodec.ComputeRootDigest(envelope),
            1,
            auxiliary,
            projectionCapabilities);
    }

    private static RouteCatalogUnavailableException Immutable()
        => new("The restricted catalog fixture authority is immutable.");
}
