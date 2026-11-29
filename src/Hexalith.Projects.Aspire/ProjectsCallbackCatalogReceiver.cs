// <copyright file="ProjectsCallbackCatalogReceiver.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Aspire;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;

/// <summary>Builds the Projects callback receiver shared by local and fixture catalogs.</summary>
public static class ProjectsCallbackCatalogReceiver
{
    /// <summary>Grants the selected EventStore resource the Projects callback paths declared in the module manifest.</summary>
    /// <typeparam name="TProject">The .NET application resource type.</typeparam>
    /// <param name="projects">The Projects domain receiver.</param>
    /// <param name="gateway">The EventStore callback caller.</param>
    /// <returns>The Projects receiver with its exact incoming invocation grants.</returns>
    public static DevelopmentRouteCatalogReceiver<TProject> Create<TProject>(
        IResourceBuilder<TProject> projects,
        IResourceBuilder<TProject> gateway)
        where TProject : class, IDotnetProgramResource, IResourceWithEnvironment
    {
        ArgumentNullException.ThrowIfNull(projects);
        ArgumentNullException.ThrowIfNull(gateway);

        return new(projects,
        [
            new(gateway, "process", ["POST"]),
            new(gateway, "replay-state", ["POST"]),
            new(gateway, "query", ["POST"]),
            new(gateway, "project", ["POST"]),
            new(gateway, "project/v2", ["POST"]),
            new(gateway, "project/v2/reconcile", ["POST"]),
            new(gateway, "project/rebuild/v1", ["POST"]),
            new(gateway, "project/rebuild/part/v1", ["POST"]),
            new(gateway, "admin/operational-index-metadata", ["POST"]),
        ]);
    }
}
