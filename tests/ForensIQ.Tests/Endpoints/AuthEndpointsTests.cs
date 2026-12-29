using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ForensIQ.Infrastructure.Persistence;
using ForensIQ.Tests.Database;
using ForensIQ.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace ForensIQ.Tests.Endpoints;

/// <summary>
/// Real-pipeline authentication tests against a disposable SQL Server database. They no-op when
/// <c>FORENSIQ_TEST_SQLSERVER_CONNECTION</c> is not configured, matching the Phase 2 schema tests.
/// </summary>
public sealed class AuthEndpointsTests
{
    private readonly ITestOutputHelper _output;

    public AuthEndpointsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Register_verify_login_and_refresh_rotates_the_session()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var session = await AuthFlow.CreateVerifiedUserAsync(client, "Alice Analyst", "alice@example.test");

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users/me");
        meRequest.UseBearer(session.AccessToken);
        using var meResponse = await client.SendAsync(meRequest);

        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await TestHttp.ReadJsonAsync(meResponse);
        me.GetProperty("email").GetString().Should().Be("alice@example.test");

        using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshRequest.UseSessionCookies(session.RefreshCookie, session.CsrfCookie, session.CsrfToken);
        using var refreshResponse = await client.SendAsync(refreshRequest);

        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var rotated = await TestHttp.ReadJsonAsync(refreshResponse);
        var rotatedRefreshCookie = TestHttp.GetSetCookie(refreshResponse.Headers, "forensiq_refresh");
        var rotatedCsrfCookie = TestHttp.GetSetCookie(refreshResponse.Headers, "forensiq_csrf");
        var rotatedCsrfToken = rotated.GetProperty("csrfToken").GetString();

        rotatedRefreshCookie.Should().NotBeNullOrWhiteSpace();
        rotatedRefreshCookie.Should().NotBe(session.RefreshCookie, "refresh tokens rotate on every use");
        rotatedCsrfCookie.Should().NotBeNullOrWhiteSpace();
        rotatedCsrfToken.Should().NotBeNullOrWhiteSpace();
        rotated.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();

        // Reusing the already-rotated token is treated as theft and revokes the whole family.
        using var reuseRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        reuseRequest.UseSessionCookies(session.RefreshCookie, session.CsrfCookie, session.CsrfToken);
        using var reuseResponse = await client.SendAsync(reuseRequest);

        reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        reuseResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        // The replacement token belongs to the revoked family and is now unusable too.
        using var familyRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        familyRequest.UseSessionCookies(rotatedRefreshCookie!, rotatedCsrfCookie!, rotatedCsrfToken);
        using var familyResponse = await client.SendAsync(familyRequest);

        familyResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_requires_the_csrf_double_submit_header()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var session = await AuthFlow.CreateVerifiedUserAsync(client, "Bob Builder", "bob@example.test");

        using var missingHeader = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        missingHeader.UseSessionCookies(session.RefreshCookie, session.CsrfCookie, csrfHeader: null);
        using var missingResponse = await client.SendAsync(missingHeader);

        missingResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var mismatchedHeader = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        mismatchedHeader.UseSessionCookies(session.RefreshCookie, session.CsrfCookie, "not-the-cookie-value");
        using var mismatchedResponse = await client.SendAsync(mismatchedHeader);

        mismatchedResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // The rejected attempts must not consume the refresh token.
        using var validRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        validRequest.UseSessionCookies(session.RefreshCookie, session.CsrfCookie, session.CsrfToken);
        using var validResponse = await client.SendAsync(validRequest);

        validResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Five_failed_logins_lock_the_account_without_revealing_which_factor_failed()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var session = await AuthFlow.CreateVerifiedUserAsync(client, "Carol Locked", "carol@example.test");

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var failed = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new { email = session.Email, password = "WrongPassword!2026" });

            failed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            var problem = await TestHttp.ReadJsonAsync(failed);
            problem.GetProperty("detail").GetString().Should().Contain("email or password");
        }

        using var locked = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = session.Email, password = AuthFlow.Password });

        locked.StatusCode.Should().Be(HttpStatusCode.Locked);

        using var unknown = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "nobody@example.test", password = AuthFlow.Password });

        unknown.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Password_reset_consumes_the_token_and_revokes_existing_sessions()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var session = await AuthFlow.CreateVerifiedUserAsync(client, "Dana Reset", "dana@example.test");
        const string newPassword = "ForensIQ!Reset2026";

        using var forgot = await client.PostAsJsonAsync(
            "/api/v1/auth/forgot-password",
            new { email = session.Email });

        forgot.StatusCode.Should().Be(HttpStatusCode.OK);
        var forgotBody = await TestHttp.ReadJsonAsync(forgot);
        var resetToken = forgotBody.GetProperty("resetToken").GetString();
        resetToken.Should().NotBeNullOrWhiteSpace();

        using var reset = await client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new { token = resetToken, newPassword });

        reset.StatusCode.Should().Be(HttpStatusCode.OK);

        using var replayed = await client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new { token = resetToken, newPassword = "ForensIQ!Another2026" });

        replayed.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var oldPassword = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = session.Email, password = AuthFlow.Password });

        oldPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var revokedSession = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        revokedSession.UseSessionCookies(session.RefreshCookie, session.CsrfCookie, session.CsrfToken);
        using var revokedResponse = await client.SendAsync(revokedSession);

        revokedResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var newLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = session.Email, password = newPassword });

        newLogin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Anonymous_weak_password_and_unknown_routes_return_the_expected_problems()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        using var meResponse = await client.GetAsync("/api/v1/users/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var workspacesResponse = await client.GetAsync("/api/v1/workspaces");
        workspacesResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var unknownResponse = await client.GetAsync("/api/v1/definitely-not-a-route");
        unknownResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var weakPassword = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { name = "Weak User", email = "weak@example.test", password = AuthFlow.WeakPassword });

        weakPassword.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        weakPassword.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var weakBody = await TestHttp.ReadJsonAsync(weakPassword);
        weakBody.GetProperty("errors").TryGetProperty("Password", out _).Should().BeTrue();

        using var invalidEmail = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { name = "Email User", email = "not-an-email", password = AuthFlow.Password });

        invalidEmail.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Registration_does_not_reveal_whether_an_email_exists()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        using var first = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { name = "First User", email = "duplicate@example.test", password = AuthFlow.Password });

        first.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var firstBody = await TestHttp.ReadJsonAsync(first);

        using var second = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { name = "Second User", email = "duplicate@example.test", password = AuthFlow.Password });

        second.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var secondBody = await TestHttp.ReadJsonAsync(second);

        firstBody.GetProperty("message").GetString()
            .Should().Be(secondBody.GetProperty("message").GetString());

        // Only the new registration exposes a development verification token.
        firstBody.GetProperty("verificationToken").GetString().Should().NotBeNullOrWhiteSpace();
        secondBody.GetProperty("verificationToken").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private async Task<TestDatabase?> CreateDatabaseAsync()
    {
        var database = await TestDatabase.CreateAsync();

        if (database is null)
        {
            _output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server endpoint tests.");
            return null;
        }

        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        return database;
    }

    private static ForensIQWebApplicationFactory CreateFactory(string connectionString) =>
        new(configureServices: services => TestServiceOverrides.UseDatabase(services, connectionString));

    // Cookie handling is manual: tests replay specific cookie/CSRF pairs (including stale ones), so
    // the handler must not silently replace them with the latest values from its own cookie jar.
    private static HttpClient CreateSessionClient(ForensIQWebApplicationFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false,
            AllowAutoRedirect = false,
        });
}
