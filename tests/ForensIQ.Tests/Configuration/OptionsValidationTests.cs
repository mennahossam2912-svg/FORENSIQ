using FluentAssertions;
using ForensIQ.Core.Configuration;
using ForensIQ.Infrastructure.Configuration;

namespace ForensIQ.Tests.Configuration;

public sealed class OptionsValidationTests
{
    private static JwtOptions ValidJwt() => new()
    {
        Issuer = "ForensIQ",
        Audience = "ForensIQ.Users",
        SigningKey = new string('k', 48),
    };

    [Fact]
    public void Valid_jwt_options_pass()
    {
        var result = new JwtOptionsValidator().Validate(null, ValidJwt());

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Short_signing_key_is_rejected()
    {
        var options = ValidJwt();
        options.SigningKey = "too-short";

        var result = new JwtOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(message => message.Contains("32 bytes", StringComparison.Ordinal));
    }

    [Fact]
    public void Missing_issuer_is_rejected()
    {
        var options = ValidJwt();
        options.Issuer = string.Empty;

        var result = new JwtOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Mock_integrations_do_not_require_endpoints()
    {
        var options = new IntegrationsOptions
        {
            Volatility = new IntegrationEndpointOptions { Mode = IntegrationMode.Mock },
            Ai = new IntegrationEndpointOptions { Mode = IntegrationMode.Mock },
        };

        var result = new IntegrationsOptionsValidator().Validate(null, options);

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Real_integration_requires_https_endpoint_and_api_key()
    {
        var options = new IntegrationsOptions
        {
            Volatility = new IntegrationEndpointOptions
            {
                Mode = IntegrationMode.Real,
                BaseUrl = "http://volatility.example.com",
            },
            Ai = new IntegrationEndpointOptions
            {
                Mode = IntegrationMode.Real,
                BaseUrl = "https://ai.example.com",
                ApiKey = "test-key",
            },
        };

        var result = new IntegrationsOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(message => message.Contains("https", StringComparison.Ordinal));
        result.Failures.Should().Contain(message => message.Contains("ApiKey", StringComparison.Ordinal));
    }

    [Fact]
    public void Real_integration_accepts_https_endpoint_with_key()
    {
        var options = new IntegrationsOptions
        {
            Volatility = new IntegrationEndpointOptions
            {
                Mode = IntegrationMode.Real,
                BaseUrl = "https://volatility.example.com",
                ApiKey = "test-key",
            },
            Ai = new IntegrationEndpointOptions
            {
                Mode = IntegrationMode.Real,
                BaseUrl = "https://ai.example.com",
                ApiKey = "test-key",
            },
        };

        var result = new IntegrationsOptionsValidator().Validate(null, options);

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Real_integration_allows_loopback_http_for_local_development()
    {
        var options = new IntegrationsOptions
        {
            Ai = new IntegrationEndpointOptions
            {
                Mode = IntegrationMode.Real,
                BaseUrl = "http://localhost:9000",
                ApiKey = "test-key",
            },
        };

        var result = new IntegrationsOptionsValidator().Validate(null, options);

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Default_storage_options_pass_upload_validation()
    {
        var result = new StorageOptionsValidator().Validate(null, new StorageOptions
        {
            RootPath = "App_Data/evidence",
        });

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Invalid_upload_extension_is_rejected()
    {
        var options = new StorageOptions
        {
            RootPath = "App_Data/evidence",
            AllowedExtensions = ".raw,.exe",
        };

        var result = new StorageOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(message => message.Contains(".exe", StringComparison.Ordinal));
    }

    [Fact]
    public void Chunk_larger_than_file_limit_is_rejected()
    {
        var options = new StorageOptions
        {
            RootPath = "App_Data/evidence",
            MaxFileSizeBytes = 1024,
            MaxChunkSizeBytes = 2048,
        };

        var result = new StorageOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(message => message.Contains("MaxChunkSizeBytes", StringComparison.Ordinal));
    }
}
