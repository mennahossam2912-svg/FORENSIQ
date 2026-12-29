using System.Net;
using FluentAssertions;
using ForensIQ.Tests.Infrastructure;

namespace ForensIQ.Tests.Endpoints;

public sealed class SecurityHeadersTests
{
    [Fact]
    public async Task Api_responses_include_security_headers()
    {
        using var factory = new ForensIQWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/unknown");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle("no-referrer");
        response.Headers.GetValues("Permissions-Policy").Should().ContainSingle("camera=(), microphone=(), geolocation=()");
        response.Headers.GetValues("Cross-Origin-Resource-Policy").Should().ContainSingle("same-origin");
        response.Headers.GetValues("Cross-Origin-Opener-Policy").Should().ContainSingle("same-origin");
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle(
            "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'");
        response.Headers.CacheControl?.NoStore.Should().BeTrue();
    }
}
