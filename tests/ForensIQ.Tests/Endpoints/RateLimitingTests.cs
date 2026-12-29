using System.Net;
using FluentAssertions;
using ForensIQ.Core.Configuration;
using ForensIQ.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ForensIQ.Tests.Endpoints;

public sealed class RateLimitingTests
{
    [Fact]
    public async Task Requests_beyond_the_configured_limit_return_429_with_retry_after()
    {
        using var factory = new ForensIQWebApplicationFactory(
            configureServices: services => services.Configure<RateLimitingOptions>(options =>
            {
                options.PermitLimit = 3;
                options.WindowSeconds = 60;
            }));

        using var client = factory.CreateClient();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            using var allowed = await client.GetAsync("/api/v1/system/info");
            allowed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var rejected = await client.GetAsync("/api/v1/system/info");

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.Should().NotBeNull();
        rejected.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}
