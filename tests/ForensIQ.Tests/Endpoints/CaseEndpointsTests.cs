using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ForensIQ.Tests.Database;
using ForensIQ.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace ForensIQ.Tests.Endpoints;

/// <summary>
/// Phase 4 case lifecycle, assignments, history and dashboard tests against the real pipeline and a
/// disposable SQL Server database. They no-op when <c>FORENSIQ_TEST_SQLSERVER_CONNECTION</c> is not
/// configured, matching the Phase 2 and Phase 3 conventions.
/// </summary>
public sealed class CaseEndpointsTests
{
    private const int SupervisorRole = 0;
    private const int InvestigatorRole = 1;

    private const int OpenStatus = 0;
    private const int InProgressStatus = 1;
    private const int UnderReviewStatus = 2;
    private const int ClosedStatus = 3;
    private const int ArchivedStatus = 4;

    private const int LowPriority = 0;
    private const int MediumPriority = 1;
    private const int CriticalPriority = 3;

    private static readonly string[] DefaultTags = ["phase4"];
    private static readonly string[] LifecycleTags = ["lateral", "smb"];

    private readonly ITestOutputHelper _output;

    public CaseEndpointsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Supervisor_creates_and_assigns_a_case_and_the_investigator_gains_access()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Case Supervisor", "case-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Case Investigator", "case-investigator@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "Case Outsider", "case-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Case Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        using (var forbiddenCreate = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/cases",
            investigator.AccessToken,
            new
            {
                workspaceId = workspace.Id,
                title = "Investigator attempt",
                priority = MediumPriority,
                tags = Array.Empty<string>(),
                assigneeIds = Array.Empty<int>(),
            }))
        {
            forbiddenCreate.StatusCode.Should().Be(
                HttpStatusCode.Forbidden,
                "only supervisors create cases");
        }

        var created = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Ransomware beacon",
            CriticalPriority,
            "REF-ALPHA",
            [investigator.UserId]);

        created.GetProperty("status").GetInt32().Should().Be(OpenStatus);
        created.GetProperty("priority").GetInt32().Should().Be(CriticalPriority);
        created.GetProperty("caseNumber").GetString().Should().StartWith("CASE-");
        created.GetProperty("assignedInvestigators").GetArrayLength().Should().Be(1);

        var caseId = created.GetProperty("id").GetInt32();

        using (var assignedRead = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}", investigator.AccessToken))
        {
            assignedRead.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var outsiderRead = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}", outsider.AccessToken))
        {
            outsiderRead.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Reassignment is idempotent-safe: an active duplicate is rejected, an invalid target is 400.
        using (var duplicate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/cases/{caseId}/assignments",
            supervisor.AccessToken,
            new { investigatorId = investigator.UserId }))
        {
            duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var outsiderTarget = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/cases/{caseId}/assignments",
            supervisor.AccessToken,
            new { investigatorId = outsider.UserId }))
        {
            outsiderTarget.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var supervisorTarget = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/cases/{caseId}/assignments",
            supervisor.AccessToken,
            new { investigatorId = supervisor.UserId }))
        {
            supervisorTarget.StatusCode.Should().Be(
                HttpStatusCode.BadRequest,
                "only active Investigators can be assigned");
        }

        using (var unassign = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/cases/{caseId}/assignments/{investigator.UserId}",
            supervisor.AccessToken))
        {
            unassign.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var revokedRead = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}", investigator.AccessToken))
        {
            revokedRead.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var reassign = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/cases/{caseId}/assignments",
            supervisor.AccessToken,
            new { investigatorId = investigator.UserId }))
        {
            reassign.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var restoredRead = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}", investigator.AccessToken))
        {
            restoredRead.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var history = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}/history", supervisor.AccessToken);
        history.StatusCode.Should().Be(HttpStatusCode.OK);

        var historyBody = await TestHttp.ReadJsonAsync(history);
        var actions = historyBody.GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("action").GetString())
            .ToArray();

        actions.Should().Contain("CaseCreated");
        actions.Should().Contain("CaseAssigned");
    }

    [Fact]
    public async Task Case_lifecycle_transitions_concurrency_and_soft_delete_are_enforced()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Lifecycle Supervisor", "lifecycle-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Lifecycle Investigator", "lifecycle-investigator@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Lifecycle Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        var created = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Lateral movement",
            MediumPriority,
            "REF-BETA",
            [investigator.UserId]);
        var caseId = created.GetProperty("id").GetInt32();
        var rowVersion = created.GetProperty("rowVersion").GetString()!;

        using (var update = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/cases/{caseId}",
            supervisor.AccessToken,
            new
            {
                title = "Lateral movement (reviewed)",
                description = "Updated description",
                referenceNumber = "REF-BETA",
                priority = LowPriority,
                tags = LifecycleTags,
                rowVersion,
            }))
        {
            update.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(update);
            var newerRowVersion = body.GetProperty("case").GetProperty("rowVersion").GetString();
            newerRowVersion.Should().NotBe(rowVersion);

            // The previous row version is stale now.
            using var stale = await SendAsync(
                client,
                HttpMethod.Put,
                $"/api/v1/cases/{caseId}",
                supervisor.AccessToken,
                new
                {
                    title = "Stale write",
                    priority = LowPriority,
                    tags = Array.Empty<string>(),
                    rowVersion,
                });
            stale.StatusCode.Should().Be(HttpStatusCode.Conflict);

            rowVersion = newerRowVersion!;
        }

        using (var invalidTransition = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/cases/{caseId}/status",
            supervisor.AccessToken,
            new { status = UnderReviewStatus, rowVersion }))
        {
            invalidTransition.StatusCode.Should().Be(
                HttpStatusCode.Conflict,
                "Open cannot jump straight to UnderReview");
        }

        using (var investigatorTransition = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/cases/{caseId}/status",
            investigator.AccessToken,
            new { status = InProgressStatus, rowVersion }))
        {
            investigatorTransition.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        rowVersion = await ChangeStatusAsync(
            client, supervisor.AccessToken, caseId, InProgressStatus, rowVersion);

        rowVersion = await ChangeStatusAsync(
            client, supervisor.AccessToken, caseId, UnderReviewStatus, rowVersion);

        using (var close = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/cases/{caseId}/status",
            supervisor.AccessToken,
            new { status = ClosedStatus, rowVersion }))
        {
            close.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(close);
            body.GetProperty("case").GetProperty("closedAtUtc").ValueKind.Should()
                .NotBe(JsonValueKind.Null);
            body.GetProperty("availableTransitions").EnumerateArray()
                .Select(item => item.GetString())
                .Should().ContainSingle("Archived");
            rowVersion = body.GetProperty("case").GetProperty("rowVersion").GetString()!;
        }

        using (var duplicateReference = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/cases",
            supervisor.AccessToken,
            new
            {
                workspaceId = workspace.Id,
                title = "Duplicate reference",
                referenceNumber = "REF-BETA",
                priority = MediumPriority,
                tags = Array.Empty<string>(),
                assigneeIds = Array.Empty<int>(),
            }))
        {
            duplicateReference.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var investigatorDelete = await SendAsync(
            client, HttpMethod.Delete, $"/api/v1/cases/{caseId}", investigator.AccessToken))
        {
            investigatorDelete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        using (var delete = await SendAsync(
            client, HttpMethod.Delete, $"/api/v1/cases/{caseId}", supervisor.AccessToken))
        {
            delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var afterDelete = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}", supervisor.AccessToken))
        {
            afterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        _ = rowVersion;
    }

    [Fact]
    public async Task Non_member_and_unassigned_investigator_receive_404_on_all_case_routes()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Scope Supervisor", "scope-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Scope Investigator", "scope-investigator@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "Scope Outsider", "scope-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Scope Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        var created = await CreateCaseAsync(
            client, supervisor.AccessToken, workspace.Id, "Unassigned case", MediumPriority);
        var caseId = created.GetProperty("id").GetInt32();
        var rowVersion = created.GetProperty("rowVersion").GetString()!;

        var probes = BuildCaseProbes(caseId, investigator.UserId, rowVersion);

        foreach (var probe in probes)
        {
            using var response = await SendAsync(
                client, probe.Method, probe.Path, outsider.AccessToken, probe.Body);
            response.StatusCode.Should().Be(
                HttpStatusCode.NotFound,
                "a non-member must not learn that case {0} exists ({1} {2})",
                caseId,
                probe.Method,
                probe.Path);
            response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        }

        foreach (var probe in probes)
        {
            using var response = await SendAsync(
                client, probe.Method, probe.Path, investigator.AccessToken, probe.Body);
            response.StatusCode.Should().Be(
                HttpStatusCode.NotFound,
                "an unassigned investigator must not learn that case {0} exists",
                caseId);
        }

        // A missing identifier looks identical to a forbidden one.
        using (var missing = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId + 10000}", supervisor.AccessToken))
        {
            missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var scopedList = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/cases?workspaceId={workspace.Id}",
            outsider.AccessToken))
        {
            scopedList.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var workspaceHistory = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/workspaces/{workspace.Id}/history",
            investigator.AccessToken))
        {
            workspaceHistory.StatusCode.Should().Be(
                HttpStatusCode.OK,
                "workspace history is readable by every active member");
        }

        using (var outsiderWorkspaceHistory = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/workspaces/{workspace.Id}/history",
            outsider.AccessToken))
        {
            outsiderWorkspaceHistory.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var assign = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/cases/{caseId}/assignments",
            supervisor.AccessToken,
            new { investigatorId = investigator.UserId }))
        {
            assign.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var history = await SendAsync(
            client, HttpMethod.Get, $"/api/v1/cases/{caseId}/history", investigator.AccessToken))
        {
            history.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(history);
            body.GetProperty("items").GetArrayLength().Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public async Task Case_list_is_scoped_by_role_and_filters_are_paginated()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "List Supervisor", "list-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "List Investigator", "list-investigator@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "List Outsider", "list-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "List Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        var assignedCase = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Alpha beacon",
            LowPriority,
            null,
            [investigator.UserId]);
        await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Beta exfiltration",
            CriticalPriority);

        using (var supervisorList = await SendAsync(
            client, HttpMethod.Get, "/api/v1/cases", supervisor.AccessToken))
        {
            supervisorList.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(supervisorList);
            body.GetProperty("totalCount").GetInt32().Should().Be(2);
        }

        using (var investigatorList = await SendAsync(
            client, HttpMethod.Get, "/api/v1/cases", investigator.AccessToken))
        {
            investigatorList.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(investigatorList);
            body.GetProperty("totalCount").GetInt32().Should().Be(1);
            body.GetProperty("items")[0].GetProperty("id").GetInt32()
                .Should().Be(assignedCase.GetProperty("id").GetInt32());
        }

        using (var filtered = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/cases?workspaceId={workspace.Id}&priority={CriticalPriority}",
            supervisor.AccessToken))
        {
            filtered.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(filtered);
            body.GetProperty("totalCount").GetInt32().Should().Be(1);
            body.GetProperty("items")[0].GetProperty("title").GetString()
                .Should().Be("Beta exfiltration");
        }

        using (var searched = await SendAsync(
            client, HttpMethod.Get, "/api/v1/cases?search=Alpha", supervisor.AccessToken))
        {
            searched.StatusCode.Should().Be(HttpStatusCode.OK);
            (await TestHttp.ReadJsonAsync(searched)).GetProperty("totalCount").GetInt32()
                .Should().Be(1);
        }

        using (var secondPage = await SendAsync(
            client, HttpMethod.Get, "/api/v1/cases?page=2&pageSize=1", supervisor.AccessToken))
        {
            secondPage.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(secondPage);
            body.GetProperty("page").GetInt32().Should().Be(2);
            body.GetProperty("totalPages").GetInt32().Should().Be(2);
            body.GetProperty("hasNextPage").GetBoolean().Should().BeFalse();
        }

        using (var oversizedPage = await SendAsync(
            client, HttpMethod.Get, "/api/v1/cases?pageSize=500", supervisor.AccessToken))
        {
            oversizedPage.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // Membership is scoped per workspace: a workspace the caller cannot join is 404, not an
        // empty page.
        var otherWorkspace = await CreateWorkspaceAsync(client, outsider.AccessToken, "Other Team");
        using (var foreignScope = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/cases?workspaceId={otherWorkspace.Id}",
            investigator.AccessToken))
        {
            foreignScope.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task Dashboard_counts_are_scoped_and_unavailable_metrics_are_reported()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Dash Supervisor", "dash-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Dash Investigator", "dash-investigator@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "Dash Outsider", "dash-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Dash Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        var assigned = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Assigned investigation",
            MediumPriority,
            null,
            [investigator.UserId]);

        var closed = await CreateCaseAsync(
            client, supervisor.AccessToken, workspace.Id, "Already closed", MediumPriority);

        var closedRowVersion = closed.GetProperty("rowVersion").GetString()!;
        await ChangeStatusAsync(
            client, supervisor.AccessToken, closed.GetProperty("id").GetInt32(), ClosedStatus, closedRowVersion);

        using (var summaryResponse = await SendAsync(
            client, HttpMethod.Get, "/api/v1/dashboard/summary", supervisor.AccessToken))
        {
            summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var summary = await TestHttp.ReadJsonAsync(summaryResponse);

            summary.GetProperty("totalCases").GetInt32().Should().Be(2);
            summary.GetProperty("activeCases").GetInt32().Should().Be(1);
            summary.GetProperty("workspaceCount").GetInt32().Should().Be(2);
            summary.GetProperty("recentCases").GetArrayLength().Should().Be(2);

            var statusCounts = summary.GetProperty("casesByStatus")
                .EnumerateArray()
                .ToDictionary(
                    item => item.GetProperty("key").GetString()!,
                    item => item.GetProperty("count").GetInt32());
            statusCounts["Open"].Should().Be(1);
            statusCounts["Closed"].Should().Be(1);
            statusCounts["Archived"].Should().Be(0);

            var unavailable = summary.GetProperty("unavailableMetrics")
                .EnumerateArray()
                .Select(item => item.GetString())
                .ToArray();
            unavailable.Should().Contain("evidence");
            unavailable.Should().Contain("findings");
        }

        using (var investigatorSummaryResponse = await SendAsync(
            client, HttpMethod.Get, "/api/v1/dashboard/summary", investigator.AccessToken))
        {
            investigatorSummaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var summary = await TestHttp.ReadJsonAsync(investigatorSummaryResponse);

            summary.GetProperty("totalCases").GetInt32().Should().Be(1);
            summary.GetProperty("activeCases").GetInt32().Should().Be(1);
            summary.GetProperty("recentCases")[0].GetProperty("id").GetInt32()
                .Should().Be(assigned.GetProperty("id").GetInt32());
        }

        using (var outsiderSummaryResponse = await SendAsync(
            client, HttpMethod.Get, "/api/v1/dashboard/summary", outsider.AccessToken))
        {
            outsiderSummaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var summary = await TestHttp.ReadJsonAsync(outsiderSummaryResponse);

            summary.GetProperty("totalCases").GetInt32().Should().Be(0);
            summary.GetProperty("workspaceCount").GetInt32().Should().Be(1);
            summary.GetProperty("unavailableMetrics").GetArrayLength().Should().Be(4);
        }
    }

    private static (HttpMethod Method, string Path, object? Body)[] BuildCaseProbes(
        int caseId,
        int investigatorId,
        string rowVersion) =>
        [
            (HttpMethod.Get, $"/api/v1/cases/{caseId}", null),
            (
                HttpMethod.Put,
                $"/api/v1/cases/{caseId}",
                new
                {
                    title = "Hijacked",
                    priority = LowPriority,
                    tags = Array.Empty<string>(),
                    rowVersion,
                }
            ),
            (
                HttpMethod.Patch,
                $"/api/v1/cases/{caseId}/status",
                new { status = ArchivedStatus, rowVersion }
            ),
            (HttpMethod.Delete, $"/api/v1/cases/{caseId}", null),
            (
                HttpMethod.Post,
                $"/api/v1/cases/{caseId}/assignments",
                new { investigatorId }
            ),
            (
                HttpMethod.Delete,
                $"/api/v1/cases/{caseId}/assignments/{investigatorId}",
                null
            ),
            (HttpMethod.Get, $"/api/v1/cases/{caseId}/history", null),
        ];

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

    private static async Task AddInvestigatorAsync(
        HttpClient client,
        string supervisorAccessToken,
        int workspaceId,
        UserSession investigator)
    {
        using var invite = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/workspaces/{workspaceId}/invitations",
            supervisorAccessToken,
            new { email = investigator.Email, role = InvestigatorRole });

        invite.StatusCode.Should().Be(HttpStatusCode.Created);
        var invitation = await TestHttp.ReadJsonAsync(invite);
        var token = invitation.GetProperty("invitationToken").GetString();
        token.Should().NotBeNullOrWhiteSpace();

        using var accept = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/workspaces/invitations/accept",
            investigator.AccessToken,
            new { token });

        accept.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<JsonElement> CreateCaseAsync(
        HttpClient client,
        string accessToken,
        int workspaceId,
        string title,
        int priority,
        string? referenceNumber = null,
        int[]? assigneeIds = null)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/cases",
            accessToken,
            new
            {
                workspaceId,
                title,
                description = (string?)null,
                referenceNumber,
                priority,
                tags = DefaultTags,
                assigneeIds = assigneeIds ?? Array.Empty<int>(),
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await TestHttp.ReadJsonAsync(response);
        return body.GetProperty("case").Clone();
    }

    private static async Task<string> ChangeStatusAsync(
        HttpClient client,
        string accessToken,
        int caseId,
        int status,
        string rowVersion)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/cases/{caseId}/status",
            accessToken,
            new { status, rowVersion });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await TestHttp.ReadJsonAsync(response);
        return body.GetProperty("case").GetProperty("rowVersion").GetString()!;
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
