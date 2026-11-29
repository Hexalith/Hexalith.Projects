// <copyright file="CreateProjectEndpointTests.ProjectId.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Builder;

using Shouldly;

using Xunit;

public sealed partial class CreateProjectEndpointTests
{
    /// <summary>Gets supplied IDs at the retained route and EventStore identity boundaries.</summary>
    public static TheoryData<string, bool> SuppliedProjectIds => new()
    {
        { "a", true },
        { "Project.Id_With-Dashes", true },
        { new string('A', 128), true },
        { new string('A', 129), false },
        { "", false },
        { " \t", false },
        { "project id", false },
        { "scope/project", false },
        { "scope:project", false },
        { ".project", false },
        { "project.", false },
        { "project\n", false },
        { "caf\u00e9", false },
    };

    /// <summary>Submits canonical IDs verbatim and rejects invalid IDs before dispatch.</summary>
    /// <param name="suppliedProjectId">The caller-supplied project ID.</param>
    /// <param name="accepted">Whether both identity boundaries admit the ID.</param>
    [Theory]
    [MemberData(nameof(SuppliedProjectIds))]
    public async Task PostProject_SuppliedProjectId_RequiresAddressableAggregateIdentity(string suppliedProjectId, bool accepted)
    {
        FakeProjectCommandSubmitter submitter = new(ProjectCommandSubmissionResult.Accepted("corr-a", idempotentReplay: false));
        WebApplication app = await StartAppAsync(submitter, tenantId: "tenant-a", principalId: "principal-a").ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            string body = JsonSerializer.Serialize(new { name = "Project", projectId = suppliedProjectId });
            using HttpRequestMessage request = RawCreateRequest(body, "idem-supplied-project-id");
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);

            if (accepted)
            {
                response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
                string actualId = submitter.Submitted.ShouldHaveSingleItem().ProjectId.Value;
                actualId.ShouldBe(suppliedProjectId);
                new AggregateIdentity("tenant-a", "projects", actualId).AggregateId.ShouldBe(actualId);
            }
            else
            {
                response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
                string problem = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
                AssertMetadataOnlyCreationRejection(CreationContractFixture(), problem, "projectId");
                submitter.Submitted.ShouldBeEmpty();
            }
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    /// <summary>Uses the pre-cutover generated ID format when the caller supplies no ID.</summary>
    /// <param name="body">The request with no ID value.</param>
    [Theory]
    [InlineData("""{"name":"Project"}""")]
    [InlineData("""{"name":"Project","projectId":null}""")]
    public async Task PostProject_WithoutProjectId_GeneratesRetainedId(string body)
    {
        FakeProjectCommandSubmitter submitter = new(ProjectCommandSubmissionResult.Accepted("corr-a", idempotentReplay: false));
        WebApplication app = await StartAppAsync(submitter, tenantId: "tenant-a", principalId: "principal-a").ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = RawCreateRequest(body, "idem-generated-project-id");
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            string generatedId = submitter.Submitted.ShouldHaveSingleItem().ProjectId.Value;
            generatedId.ShouldMatch("\\A[0-9a-f]{32}\\z");
            new AggregateIdentity("tenant-a", "projects", generatedId).AggregateId.ShouldBe(generatedId);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }
}
