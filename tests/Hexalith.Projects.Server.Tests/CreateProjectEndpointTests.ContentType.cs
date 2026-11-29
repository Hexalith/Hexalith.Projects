// <copyright file="CreateProjectEndpointTests.ContentType.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using Hexalith.Projects.Server;

using Microsoft.AspNetCore.Builder;

using Shouldly;

using Xunit;

public sealed partial class CreateProjectEndpointTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("text/plain")]
    [InlineData("application/json; charset=unsupported-charset")]
    [InlineData("application/json; charset=utf-7")]
    public async Task PostProject_InvalidContentType_ReturnsBodyValidationWithoutSubmitting(string? contentType)
    {
        RequestBodyReadCounter counter = new();
        FakeProjectCommandSubmitter submitter = new(ProjectCommandSubmissionResult.Accepted("corr-a", idempotentReplay: false));
        WebApplication app = await StartAppAsync(
            submitter, tenantId: "tenant-a", principalId: "principal-a", configurePipeline: counter.Install).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = RawCreateRequest("""{"name":"Content type check"}""", "idem-content-type");
            request.Content!.Headers.ContentType = contentType is null ? null : MediaTypeHeaderValue.Parse(contentType);
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            AssertMetadataOnlyCreationRejection(CreationContractFixture(), body, "body");
            body.ShouldNotContain("Content type check");
            counter.BytesRead.ShouldBe(0L);
            submitter.Submitted.ShouldBeEmpty();
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task PostProject_UnauthorizedWithInvalidContentType_ReturnsSafeDenialWithoutReadingBody()
    {
        RequestBodyReadCounter counter = new();
        FakeProjectCommandSubmitter submitter = new(ProjectCommandSubmissionResult.Accepted("corr-a", idempotentReplay: false));
        WebApplication app = await StartAppAsync(
            submitter, tenantId: null, principalId: null, configurePipeline: counter.Install).ConfigureAwait(true);
        try
        {
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = RawCreateRequest("""{"name":"Content type check"}""", "idem-content-type");
            request.Content!.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            using JsonDocument document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            JsonElement details = document.RootElement.GetProperty("details");
            details.GetProperty("visibility").GetString().ShouldBe("redacted");
            details.TryGetProperty("rejectedField", out _).ShouldBeFalse();
            counter.BytesRead.ShouldBe(0L);
            submitter.Submitted.ShouldBeEmpty();
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData("application/json", false)]
    [InlineData("application/vnd.hexalith+json", false)]
    [InlineData("application/json; charset=utf-16", true)]
    public async Task PostProject_SupportedContentType_SubmitsCreate(string contentType, bool useUtf16)
    {
        FakeProjectCommandSubmitter submitter = new(ProjectCommandSubmissionResult.Accepted("corr-a", idempotentReplay: false));
        WebApplication app = await StartAppAsync(submitter, tenantId: "tenant-a", principalId: "principal-a").ConfigureAwait(true);
        try
        {
            const string projectName = "Projet Café";
            const string body = """{"name":"Projet Café"}""";
            Encoding encoding = useUtf16 ? Encoding.Unicode : Encoding.UTF8;
            using HttpClient client = new() { BaseAddress = new Uri(app.Urls.First()) };
            using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/projects")
            {
                Content = new ByteArrayContent(encoding.GetBytes(body)),
            };
            request.Headers.Add("Idempotency-Key", "idem-content-type");
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            submitter.Submitted.ShouldHaveSingleItem().Name.ShouldBe(projectName);
        }
        finally
        {
            await StopAsync(app).ConfigureAwait(true);
        }
    }
}
