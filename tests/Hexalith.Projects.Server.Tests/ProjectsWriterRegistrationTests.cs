// <copyright file="ProjectsWriterRegistrationTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.DomainService;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

/// <summary>Checks writer and replay composition through the Projects host entry point.</summary>
public sealed class ProjectsWriterRegistrationTests
{
    private const string Domain = "projects";

    /// <summary>Verifies that the keyed writer and replay use the same implementation, independent of unkeyed DI.</summary>
    [Fact]
    public void ProjectsHostRegistersOneWriterAndItsMatchingReplay()
    {
        WebApplicationBuilder builder = CreateProductionBuilder();
        builder.AddProjectsDomainService();
        builder.Services.AddTransient<IDomainProcessor>(_ => throw new InvalidOperationException("Unkeyed processor must stay unused."));
        using WebApplication app = builder.Build();
        using IServiceScope scope = app.Services.CreateScope();

        IDomainProcessor writer = scope.ServiceProvider.GetKeyedServices<IDomainProcessor>(Domain)
            .ShouldHaveSingleItem().ShouldBeOfType<ProjectsDomainProcessor>();
        IAsyncAggregateReplay replay = scope.ServiceProvider.GetKeyedServices<IAsyncAggregateReplay>(Domain)
            .ShouldHaveSingleItem();

        replay.GetType().ShouldBe(writer.GetType());
        replay.CanReplayAggregateType(Domain).ShouldBeTrue();
    }

    /// <summary>Refuses a second keyed writer regardless of its registration order.</summary>
    /// <param name="addBeforeProjects">Whether to add the conflicting writer before the Projects composition.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProjectsHostRefusesTwoKeyedWriters(bool addBeforeProjects)
    {
        WebApplicationBuilder builder = CreateProductionBuilder();
        if (addBeforeProjects)
        {
            AddDuplicateWriter(builder.Services);
        }

        builder.AddProjectsDomainService();
        if (!addBeforeProjects)
        {
            AddDuplicateWriter(builder.Services);
        }

        await AssertStartupRefusedAsync(builder, "Expected exactly one keyed IDomainProcessor for domain 'projects', found 2.");
    }

    /// <summary>Refuses both explicit and wildcard async writers that would take precedence over the Projects writer.</summary>
    /// <param name="useWildcard">Whether to register the competing writer as a wildcard fallback.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProjectsHostRefusesCompetingAsyncWriter(bool useWildcard)
    {
        WebApplicationBuilder builder = CreateProductionBuilder();
        builder.AddProjectsDomainService();
        object key = useWildcard ? KeyedService.AnyKey : Domain;
        builder.Services.AddKeyedSingleton<IAsyncDomainProcessor>(key, new CompetingProjectsAsyncWriter());

        await AssertStartupRefusedAsync(builder, "A competing keyed IAsyncDomainProcessor is registered for domain 'projects'.");
    }

    /// <summary>Refuses a second replay even when the writer is unique.</summary>
    [Fact]
    public async Task ProjectsHostRefusesTwoKeyedReplayHandlers()
    {
        WebApplicationBuilder builder = CreateProductionBuilder();
        builder.AddProjectsDomainService();
        builder.Services.AddKeyedTransient<IAsyncAggregateReplay>(Domain,
            (services, _) => services.GetRequiredService<ProjectsDomainProcessor>());

        await AssertStartupRefusedAsync(builder, "Expected exactly one keyed IAsyncAggregateReplay matching the writer for domain 'projects'.");
    }

    private static WebApplicationBuilder CreateProductionBuilder()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["urls"] = "http://127.0.0.1:0",
            ["APP_API_TOKEN"] = "isolated-writer-fixture-channel",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "RS256",
            ["Authentication:JwtBearer:Authority"] = "https://writer-fixture.example.test",
            ["Authentication:JwtBearer:Issuer"] = "https://writer-fixture.example.test",
            ["Authentication:JwtBearer:Audience"] = "projects",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
        });
        return builder;
    }

    private static void AddDuplicateWriter(IServiceCollection services)
        => services.AddKeyedTransient<IDomainProcessor>(Domain,
            (provider, _) => provider.GetRequiredService<ProjectsDomainProcessor>());

    private static async Task AssertStartupRefusedAsync(WebApplicationBuilder builder, string message)
    {
        WebApplication app = builder.Build();
        await using (app.ConfigureAwait(true))
        {
            app.UseEventStoreDomainService();
            app.MapProjectsHumanEndpoints();

            InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(
                () => app.StartAsync(TestContext.Current.CancellationToken)).ConfigureAwait(true);

            failure.Message.ShouldBe(message);
            app.Urls.ShouldBeEmpty();
        }
    }
}
