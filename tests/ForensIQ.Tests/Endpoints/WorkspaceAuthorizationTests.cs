using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using ForensIQ.Tests.Database;
using ForensIQ.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace ForensIQ.Tests.Endpoints;

/// <summary>
/// Object-level workspace authorization: a non-member must always see 404 (existence is never
/// revealed), a member without the required role must see 403, and owner/self protections hold.
/// These tests use the real pipeline and a disposable SQL Server database; they no-op when
/// <c>FORENSIQ_TEST_SQLSERVER_CONNECTION</c> is not configured.
/// </summary>
public sealed class WorkspaceAuthorizationTests
{
    private const int SupervisorRole = 0;
    private const int InvestigatorRole = 1;

    private readonly ITestOutputHelper _output;

    public WorkspaceAuthorizationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Non_member_receives_404_on_every_workspace_route()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var owner = await AuthFlow.CreateVerifiedUserAsync(client, "Owner One", "owner1@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(client, "Outsider", "outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, owner.AccessToken, "Alpha Team");

        // The owner can read the workspace, proving the identifier itself is valid.
        using (var ownerResponse = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}", owner.AccessToken))
        {
            ownerResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var probes = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}", null),
            (HttpMethod.Put, $"/api/v1/workspaces/{workspace.Id}", new { name = "Hijacked" }),
            (HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}/members", null),
            (HttpMethod.Put, $"/api/v1/workspaces/{workspace.Id}/members/{owner.UserId}/role", new { role = InvestigatorRole }),
            (HttpMethod.Delete, $"/api/v1/workspaces/{workspace.Id}/members/{owner.UserId}", null),
            (HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}/invitations", null),
            (HttpMethod.Post, $"/api/v1/workspaces/{workspace.Id}/invitations", new { email = "probe@example.test", role = InvestigatorRole }),
            (HttpMethod.Delete, $"/api/v1/workspaces/{workspace.Id}/invitations/1", null),
        };

        foreach (var probe in probes)
        {
            using var response = await SendAsync(client, probe.Method, probe.Path, outsider.AccessToken, probe.Body);
            response.StatusCode.Should().Be(
                HttpStatusCode.NotFound,
                "{0} {1} must not reveal that another tenant's workspace exists",
                probe.Method,
                probe.Path);
            response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        }

        // A purely missing identifier produces the same 404 for a legitimate user.
        using var missing = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id + 10000}", owner.AccessToken);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Nothing was changed by the rejected probes.
        using var verify = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}", owner.AccessToken);
        verify.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyBody = await TestHttp.ReadJsonAsync(verify);
        verifyBody.GetProperty("name").GetString().Should().Be("Alpha Team");
    }

    [Fact]
    public async Task Investigator_can_read_but_supervisor_only_actions_return_403()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var owner = await AuthFlow.CreateVerifiedUserAsync(client, "Owner Two", "owner2@example.test");
        var member = await AuthFlow.CreateVerifiedUserAsync(client, "Member Two", "member2@example.test");

        var workspace = await CreateWorkspaceAsync(client, owner.AccessToken, "Beta Team");

        var invitation = await InviteAsync(
            client, owner.AccessToken, workspace.Id, member.Email, InvestigatorRole);
        invitation.Token.Should().NotBeNullOrWhiteSpace();

        using (var accept = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/workspaces/invitations/accept",
            member.AccessToken,
            new { token = invitation.Token }))
        {
            accept.StatusCode.Should().Be(HttpStatusCode.OK);
            var accepted = await TestHttp.ReadJsonAsync(accept);
            accepted.GetProperty("role").GetInt32().Should().Be(InvestigatorRole);
        }

        using (var read = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}", member.AccessToken))
        {
            read.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var members = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}/members", member.AccessToken))
        {
            members.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Supervisors create an extra pending invitation so the member has a target to attack.
        var pending = await InviteAsync(
            client, owner.AccessToken, workspace.Id, "pending@example.test", InvestigatorRole);

        var forbidden = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Put, $"/api/v1/workspaces/{workspace.Id}", new { name = "Renamed By Member" }),
            (HttpMethod.Put, $"/api/v1/workspaces/{workspace.Id}/members/{member.UserId}/role", new { role = SupervisorRole }),
            (HttpMethod.Delete, $"/api/v1/workspaces/{workspace.Id}/members/{owner.UserId}", null),
            (HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}/invitations", null),
            (HttpMethod.Post, $"/api/v1/workspaces/{workspace.Id}/invitations", new { email = "spam@example.test", role = InvestigatorRole }),
            (HttpMethod.Delete, $"/api/v1/workspaces/{workspace.Id}/invitations/{pending.Id}", null),
        };

        foreach (var probe in forbidden)
        {
            using var response = await SendAsync(client, probe.Method, probe.Path, member.AccessToken, probe.Body);
            response.StatusCode.Should().Be(
                HttpStatusCode.Forbidden,
                "{0} {1} requires the Supervisor role",
                probe.Method,
                probe.Path);
        }

        // The rejected attempts changed nothing.
        using var verify = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}", owner.AccessToken);
        var verifyBody = await TestHttp.ReadJsonAsync(verify);
        verifyBody.GetProperty("name").GetString().Should().Be("Beta Team");
    }

    [Fact]
    public async Task Invitation_requires_a_matching_email_and_the_owner_cannot_be_demoted_or_removed()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var owner = await AuthFlow.CreateVerifiedUserAsync(client, "Owner Three", "owner3@example.test");
        var supervisor = await AuthFlow.CreateVerifiedUserAsync(client, "Second Supervisor", "supervisor3@example.test");
        var wrongAccount = await AuthFlow.CreateVerifiedUserAsync(client, "Wrong Account", "wrong3@example.test");

        var workspace = await CreateWorkspaceAsync(client, owner.AccessToken, "Gamma Team");
        var invitation = await InviteAsync(
            client, owner.AccessToken, workspace.Id, supervisor.Email, SupervisorRole);

        // A signed-in account whose email differs cannot consume the invitation.
        using (var mismatch = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/workspaces/invitations/accept",
            wrongAccount.AccessToken,
            new { token = invitation.Token }))
        {
            mismatch.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var accept = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/workspaces/invitations/accept",
            supervisor.AccessToken,
            new { token = invitation.Token }))
        {
            accept.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Invitations are single use.
        using (var replay = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/workspaces/invitations/accept",
            supervisor.AccessToken,
            new { token = invitation.Token }))
        {
            replay.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // The owner keeps the Supervisor role.
        using (var demoteOwner = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/workspaces/{workspace.Id}/members/{owner.UserId}/role",
            supervisor.AccessToken,
            new { role = InvestigatorRole }))
        {
            demoteOwner.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var removeOwner = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/workspaces/{workspace.Id}/members/{owner.UserId}",
            supervisor.AccessToken))
        {
            removeOwner.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var removeSelf = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/workspaces/{workspace.Id}/members/{supervisor.UserId}",
            supervisor.AccessToken))
        {
            removeSelf.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // The owner cannot demote themselves either.
        using (var selfDemote = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/workspaces/{workspace.Id}/members/{owner.UserId}/role",
            owner.AccessToken,
            new { role = InvestigatorRole }))
        {
            selfDemote.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using var members = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/workspaces/{workspace.Id}/members", owner.AccessToken);
        members.StatusCode.Should().Be(HttpStatusCode.OK);
        var membersBody = await TestHttp.ReadJsonAsync(members);
        var items = membersBody.GetProperty("items");

        items.EnumerateArray().Should().Contain(
            item => item.GetProperty("email").GetString() == owner.Email
                && item.GetProperty("role").GetInt32() == SupervisorRole);
        items.EnumerateArray().Should().Contain(
            item => item.GetProperty("email").GetString() == supervisor.Email
                && item.GetProperty("role").GetInt32() == SupervisorRole);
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

    private static HttpClient CreateSessionClient(ForensIQWebApplicationFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false,
            AllowAutoRedirect = false,
        });

    private static async Task<(int Id, string Name)> CreateWorkspaceAsync(
        HttpClient client,
        string accessToken,
        string name)
    {
        using var response = await SendAsync(
            client, HttpMethod.Post, "/api/v1/workspaces", accessToken, new { name });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await TestHttp.ReadJsonAsync(response);

        return (body.GetProperty("id").GetInt32(), body.GetProperty("name").GetString() ?? string.Empty);
    }

    private static async Task<(int Id, string Token)> InviteAsync(
        HttpClient client,
        string accessToken,
        int workspaceId,
        string email,
        int role)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/workspaces/{workspaceId}/invitations",
            accessToken,
            new { email, role });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await TestHttp.ReadJsonAsync(response);

        return (
            body.GetProperty("id").GetInt32(),
            body.GetProperty("invitationToken").GetString() ?? string.Empty);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string accessToken,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.UseBearer(accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }
}
