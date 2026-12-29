using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using ForensIQ.Api.Middleware;
using ForensIQ.Tests.Infrastructure;

namespace ForensIQ.Tests.Endpoints;

public sealed class ErrorHandlingTests
{
    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/problem+json"));

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status").GetInt32().Should().Be(404);
        json.RootElement.GetProperty("correlationId").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Well_formed_correlation_id_is_echoed_and_used_in_problem_details()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        const string correlationId = "case-2026_analysis.1";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationId);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/problem+json"));

        using var response = await client.SendAsync(request);

        response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Should().ContainSingle(correlationId);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("correlationId").GetString().Should().Be(correlationId);
    }

    [Fact]
    public async Task Unsafe_correlation_id_is_replaced()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, "bad value <script>");

        using var response = await client.SendAsync(request);

        var correlationId = response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
        correlationId.Should().NotBe("bad value <script>");
        correlationId.Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task Unhandled_exception_returns_500_without_leaking_details()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/test/throw");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/problem+json"));

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("super-secret-internal-detail");
        body.Should().NotContain("InvalidOperationException");
        body.Should().NotContain("at ForensIQ");

        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("status").GetInt32().Should().Be(500);
        json.RootElement.GetProperty("correlationId").GetString().Should().NotBeNullOrWhiteSpace();
    }
}
