// <copyright file="ProjectsAuthorizationStartupTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using Hexalith.Projects.Authorization;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

/// <summary>Verifies the Projects authorization requirements at host startup.</summary>
public sealed class ProjectsAuthorizationStartupTests
{
    /// <summary>Refuses either permissive provider outside Development, even with a later deny-all registration.</summary>
    [Theory]
    [InlineData("Production", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", true)]
    [InlineData("Staging", false)]
    public async Task ProductionCapableRuntimeRejectsPermissiveProvider(string environment, bool useAllowingValidator)
    {
        WebApplicationBuilder builder = CreateRuntimeBuilder(environment);
        if (useAllowingValidator)
        {
            builder.Services.AddSingleton<IProjectEventStoreAuthorizationValidator, AllowingProjectEventStoreAuthorizationValidator>();
            builder.Services.AddSingleton<IProjectEventStoreAuthorizationValidator, DenyAllProjectEventStoreAuthorizationValidator>();
        }
        else
        {
            builder.Services.AddSingleton<IProjectDaprPolicyEvidenceProvider>(_ => new AllowingProjectDaprPolicyEvidenceProvider());
        }

        await using WebApplication app = builder.Build();
        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));
        failure.Message.ShouldContain("Projects allow-all authorization providers require explicit Development composition");
        app.Urls.ShouldBeEmpty();
    }

    /// <summary>Starts the embedded production runtime with its fail-closed default providers.</summary>
    [Fact]
    public async Task ProductionRuntimeStartsWithFailClosedDefaults()
    {
        await using WebApplication app = CreateRuntimeBuilder(Environments.Production).Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
        app.Urls.ShouldHaveSingleItem();
    }

    private static WebApplicationBuilder CreateRuntimeBuilder(string environment)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration["urls"] = "http://127.0.0.1:0";
        builder.Services.AddProjectsServer();
        builder.Services.AddProjectsServerRuntimeInfrastructure();
        return builder;
    }
}
