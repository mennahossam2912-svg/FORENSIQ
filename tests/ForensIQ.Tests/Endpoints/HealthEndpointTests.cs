using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using ForensIQ.Tests.Infrastructure;

namespace ForensIQ.Tests.Endpoints;

public sealed class HealthEndpointTests
{
    [Fact]
    public async Task Liveness_is_anonymous_and_healthy()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetString().Should().Be("Healthy");
    }

    [Fact]
    public async Task Readiness_reports_database_check_as_healthy()
    {
        using var factory = new ForensIQWebApplicationFactory(databaseHealthy: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetString().Should().Be("Healthy");

        var checks = json.RootElement.GetProperty("checks").EnumerateArray().ToList();
        checks.Should().Contain(check =>
            check.GetProperty("name").GetString() == "database" &&
            check.GetProperty("status").GetString() == "Healthy");
    }

    [Fact]
    public async Task Readiness_returns_503_when_a_ready_check_fails()
    {
        using var factory = new ForensIQWebApplicationFactory(databaseHealthy: false);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetString().Should().Be("Unhealthy");
    }

    [Fact]
    public async Task Health_responses_are_not_cacheable()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live");

        response.Headers.CacheControl?.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task Health_responses_do_not_expose_exception_details()
    {
        using var factory = new ForensIQWebApplicationFactory(databaseHealthy: false);
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/ready");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        body.Should().NotContain("Stub check is unhealthy.");
        body.Should().NotContain("Exception");
    }
}
