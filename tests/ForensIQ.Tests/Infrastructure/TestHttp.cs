using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace ForensIQ.Tests.Infrastructure;

/// <summary>An authenticated test session captured from the real login response and Set-Cookie headers.</summary>
internal sealed record UserSession(
    int UserId,
    string Name,
    string Email,
    string AccessToken,
    string CsrfToken,
    string RefreshCookie,
    string CsrfCookie);

/// <summary>Small HTTP helpers shared by the Phase 3 endpoint tests.</summary>
internal static class TestHttp
{
    internal static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var text = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    internal static string? GetSetCookie(HttpResponseHeaders headers, string name)
    {
        ArgumentNullException.ThrowIfNull(headers);

        if (!headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            var separator = value.IndexOf(';', StringComparison.Ordinal);
            var pair = separator >= 0 ? value[..separator] : value;
            var equals = pair.IndexOf('=', StringComparison.Ordinal);

            if (equals <= 0)
            {
                continue;
            }

            if (string.Equals(pair[..equals], name, StringComparison.Ordinal))
            {
                return Uri.UnescapeDataString(pair[(equals + 1)..]);
            }
        }

        return null;
    }

    internal static void UseBearer(this HttpRequestMessage request, string accessToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }

    internal static void UseSessionCookies(
        this HttpRequestMessage request,
        string refreshCookie,
        string csrfCookie,
        string? csrfHeader)
    {
        ArgumentNullException.ThrowIfNull(request);

        request.Headers.Add(
            "Cookie",
            $"forensiq_refresh={refreshCookie}; forensiq_csrf={csrfCookie}");

        if (!string.IsNullOrWhiteSpace(csrfHeader))
        {
            request.Headers.Add("X-CSRF-Token", csrfHeader);
        }
    }
}

/// <summary>Drives the real registration, verification and login endpoints.</summary>
internal static class AuthFlow
{
    internal const string Password = "ForensIQ!Test2026";
    internal const string WeakPassword = "short";

    internal static async Task<UserSession> CreateVerifiedUserAsync(
        HttpClient client,
        string name,
        string email)
    {
        using var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { name, email, password = Password });

        register.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var registration = await TestHttp.ReadJsonAsync(register);
        var verificationToken = registration.GetProperty("verificationToken").GetString();
        verificationToken.Should().NotBeNullOrWhiteSpace();

        using var verify = await client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new { token = verificationToken });

        verify.StatusCode.Should().Be(HttpStatusCode.OK);

        return await LoginAsync(client, email, Password);
    }

    internal static async Task<UserSession> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        using var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });

        login.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await TestHttp.ReadJsonAsync(login);
        var refreshCookie = TestHttp.GetSetCookie(login.Headers, "forensiq_refresh");
        var csrfCookie = TestHttp.GetSetCookie(login.Headers, "forensiq_csrf");

        refreshCookie.Should().NotBeNullOrWhiteSpace();
        csrfCookie.Should().NotBeNullOrWhiteSpace();

        var user = body.GetProperty("user");

        return new UserSession(
            user.GetProperty("id").GetInt32(),
            user.GetProperty("name").GetString() ?? string.Empty,
            user.GetProperty("email").GetString() ?? string.Empty,
            body.GetProperty("accessToken").GetString() ?? string.Empty,
            body.GetProperty("csrfToken").GetString() ?? string.Empty,
            refreshCookie!,
            csrfCookie!);
    }
}
