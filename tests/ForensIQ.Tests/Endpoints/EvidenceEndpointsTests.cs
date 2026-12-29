using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using ForensIQ.Api.Services;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Storage;
using ForensIQ.Tests.Database;
using ForensIQ.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace ForensIQ.Tests.Endpoints;

/// <summary>
/// Phase 5 evidence endpoints against the real API pipeline and a disposable SQL Server database.
/// They no-op when <c>FORENSIQ_TEST_SQLSERVER_CONNECTION</c> is not configured.
/// </summary>
public sealed class EvidenceEndpointsTests
{
    private const int SupervisorRole = 0;
    private const int InvestigatorRole = 1;
    private const int MemoryDumpType = 0;
    private const int OtherType = 1;
    private const int MediumPriority = 1;

    private const int CreatedStatus = 0;
    private const int UploadingStatus = 1;
    private const int UploadedStatus = 2;
    private const int VerifiedStatus = 3;
    private const int RejectedStatus = 4;
    private const int DeletedStatus = 5;
    private const int FailedStatus = 6;

    private const int SessionCreated = 0;
    private const int SessionUploading = 1;
    private const int SessionCompleted = 3;
    private const int SessionRejected = 5;
    private const int SessionExpired = 4;
    private const int SessionAborted = 6;

    private const int OutcomeNotRequested = 0;
    private const int OutcomeSucceeded = 1;

    private static readonly byte[] Payload = Encoding.UTF8.GetBytes("0123456789");
    private static readonly byte[] AlternatePayload = Encoding.UTF8.GetBytes("abcdefghij");
    private static readonly string[] Phase5Tags = ["phase5"];
    private static readonly string PayloadHash = Convert
        .ToHexString(SHA256.HashData(Payload))
        .ToLowerInvariant();
    private static readonly string AlternatePayloadHash = Convert
        .ToHexString(SHA256.HashData(AlternatePayload))
        .ToLowerInvariant();

    private readonly ITestOutputHelper _output;

    public EvidenceEndpointsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Resumable_upload_streams_hashes_verifies_and_records_custody()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Evidence Supervisor", "evidence-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Evidence Investigator", "evidence-investigator@example.test");
        var unassigned = await AuthFlow.CreateVerifiedUserAsync(
            client, "Evidence Unassigned", "evidence-unassigned@example.test");
        var witness = await AuthFlow.CreateVerifiedUserAsync(
            client, "Evidence Witness", "evidence-witness@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "Evidence Outsider", "evidence-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Evidence Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, unassigned);
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, witness);

        var createdCase = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Memory image evidence",
            MediumPriority,
            [investigator.UserId, witness.UserId]);
        var caseId = createdCase.GetProperty("id").GetInt32();

        object StartBody(string fileName) => new
        {
            fileName,
            description = "uploaded through the real API",
            sizeBytes = Payload.Length,
            chunkSizeBytes = 6,
            totalChunks = 2,
            evidenceType = MemoryDumpType,
        };

        using (var anonymous = await SendAsync(client, HttpMethod.Post, $"/api/v1/cases/{caseId}/evidence/uploads", null, StartBody("memory.raw")))
        {
            anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var outsiderStart = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/cases/{caseId}/evidence/uploads",
                   outsider.AccessToken,
                   StartBody("memory.raw")))
        {
            outsiderStart.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var unassignedStart = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/cases/{caseId}/evidence/uploads",
                   unassigned.AccessToken,
                   StartBody("memory.raw")))
        {
            unassignedStart.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var badExtension = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/cases/{caseId}/evidence/uploads",
                   investigator.AccessToken,
                   StartBody("memory.exe")))
        {
            badExtension.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        var started = await StartUploadAsync(
            client,
            investigator.AccessToken,
            caseId,
            @"..\..\memory.raw");
        var evidenceId = started.EvidenceId;
        var sessionId = started.SessionId;

        started.Evidence.GetProperty("fileName").GetString().Should().Be("memory.raw");
        started.Session.GetProperty("status").GetInt32().Should().Be(SessionCreated);

        await using (var db = database.CreateContext())
        {
            var stored = await db.Evidence.AsNoTracking().FirstAsync(item => item.Id == evidenceId);
            stored.FileName.Should().Be("memory.raw");
            stored.StorageName.Contains("memory", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
            stored.StoragePath.Contains(stored.StorageName, StringComparison.Ordinal).Should().BeTrue();
        }

        using (var outsiderSession = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/uploads/{sessionId}",
                   outsider.AccessToken))
        {
            outsiderSession.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var wrongOrder = await SendChunkAsync(client, investigator.AccessToken, sessionId, 1, Payload[6..]))
        {
            wrongOrder.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var firstChunk = await SendChunkAsync(client, investigator.AccessToken, sessionId, 0, Payload[..6]))
        {
            firstChunk.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(firstChunk);
            body.GetProperty("status").GetInt32().Should().Be(SessionUploading);
            body.GetProperty("receivedChunks").GetArrayLength().Should().Be(1);
            body.GetProperty("receivedBytes").GetInt64().Should().Be(6);
        }

        using (var duplicate = await SendChunkAsync(client, investigator.AccessToken, sessionId, 0, Payload[..6]))
        {
            duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var getSession = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/uploads/{sessionId}",
                   investigator.AccessToken))
        {
            getSession.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(getSession);
            body.GetProperty("receivedChunks").EnumerateArray()
                .Select(item => item.GetInt32()).Should().Equal(0);
        }

        using (var earlyComplete = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/uploads/{sessionId}/complete",
                   investigator.AccessToken,
                   new { clientSha256 = PayloadHash }))
        {
            earlyComplete.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        using (var secondChunk = await SendChunkAsync(client, investigator.AccessToken, sessionId, 1, Payload[6..]))
        {
            secondChunk.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(secondChunk);
            body.GetProperty("receivedChunks").GetArrayLength().Should().Be(2);
            body.GetProperty("receivedBytes").GetInt64().Should().Be(Payload.Length);
        }

        using (var wrongHash = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/uploads/{sessionId}/complete",
                   investigator.AccessToken,
                   new { clientSha256 = new string('0', 64) }))
        {
            wrongHash.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        await using (var db = database.CreateContext())
        {
            var rejected = await db.Evidence.AsNoTracking().FirstAsync(item => item.Id == evidenceId);
            rejected.EvidenceStatus.Should().Be(EvidenceStatus.Rejected);
            var rejectedSession = await db.UploadSessions.AsNoTracking()
                .FirstAsync(item => item.Id == sessionId);
            rejectedSession.UploadSessionStatus.Should().Be(UploadSessionStatus.Rejected);
        }

        using (var completeAgain = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/uploads/{sessionId}/complete",
                   investigator.AccessToken,
                   new { clientSha256 = PayloadHash }))
        {
            completeAgain.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        var accepted = await UploadAsync(client, investigator.AccessToken, caseId, PayloadHash);
        accepted.Evidence.GetProperty("evidenceStatus").GetInt32().Should().Be(UploadedStatus);
        accepted.Evidence.GetProperty("integrityHash").GetString().Should().Be(PayloadHash);
        accepted.Evidence.GetProperty("hashAlgorithm").GetString().Should().Be("SHA-256");
        accepted.Session.GetProperty("status").GetInt32().Should().Be(SessionCompleted);

        // Every new endpoint rejects anonymous callers before any data is touched.
        using (var anonymousList = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/cases/{caseId}/evidence", null))
        {
            anonymousList.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousSession = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/uploads/{accepted.SessionId}", null))
        {
            anonymousSession.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousChunk = await SendChunkAsync(
                   client, null, accepted.SessionId, 0, Payload[..6]))
        {
            anonymousChunk.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousComplete = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/uploads/{accepted.SessionId}/complete",
                   null,
                   new { clientSha256 = PayloadHash }))
        {
            anonymousComplete.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousAbort = await SendAsync(
                   client, HttpMethod.Delete, $"/api/v1/evidence/uploads/{accepted.SessionId}", null))
        {
            anonymousAbort.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousGet = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}", null))
        {
            anonymousGet.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousVerify = await SendAsync(
                   client, HttpMethod.Post, $"/api/v1/evidence/{accepted.EvidenceId}/verify", null))
        {
            anonymousVerify.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousDownload = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}/download", null))
        {
            anonymousDownload.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousCustody = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}/custody", null))
        {
            anonymousCustody.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousDelete = await SendAsync(
                   client, HttpMethod.Delete, $"/api/v1/evidence/{accepted.EvidenceId}", null))
        {
            anonymousDelete.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using (var anonymousRawDump = await SendAsync(
                   client, HttpMethod.Post, $"/api/v1/evidence/{accepted.EvidenceId}/raw-dump/deletion", null))
        {
            anonymousRawDump.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // A confirmed but unassigned Investigator and a complete outsider get 404, never 403.
        using (var unassignedGet = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}", unassigned.AccessToken))
        {
            unassignedGet.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var outsiderGet = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}", outsider.AccessToken))
        {
            outsiderGet.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var witnessSession = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/uploads/{accepted.SessionId}",
                   witness.AccessToken))
        {
            witnessSession.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var witnessChunk = await SendChunkAsync(
                   client, witness.AccessToken, accepted.SessionId, 0, Payload[..6]))
        {
            witnessChunk.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var witnessComplete = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/uploads/{accepted.SessionId}/complete",
                   witness.AccessToken,
                   new { clientSha256 = PayloadHash }))
        {
            witnessComplete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Assigned case members may read evidence, but only the uploader or a Supervisor may change it.
        using (var witnessGet = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}", witness.AccessToken))
        {
            witnessGet.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var witnessDownload = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/evidence/{accepted.EvidenceId}/download", witness.AccessToken))
        {
            witnessDownload.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var witnessCustody = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/{accepted.EvidenceId}/custody",
                   witness.AccessToken))
        {
            witnessCustody.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var witnessVerify = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{accepted.EvidenceId}/verify",
                   witness.AccessToken))
        {
            witnessVerify.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        using (var witnessDelete = await SendAsync(
                   client, HttpMethod.Delete, $"/api/v1/evidence/{accepted.EvidenceId}", witness.AccessToken))
        {
            witnessDelete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        using (var witnessRawDump = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{accepted.EvidenceId}/raw-dump/deletion",
                   witness.AccessToken))
        {
            witnessRawDump.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        using (var verify = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{accepted.EvidenceId}/verify",
                   supervisor.AccessToken))
        {
            verify.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(verify);
            body.GetProperty("evidenceStatus").GetInt32().Should().Be(VerifiedStatus);
            body.GetProperty("verifiedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
        }

        using (var download = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/{accepted.EvidenceId}/download",
                   investigator.AccessToken))
        {
            download.StatusCode.Should().Be(HttpStatusCode.OK);
            (await download.Content.ReadAsByteArrayAsync()).Should().Equal(Payload);
        }

        using (var custody = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/{accepted.EvidenceId}/custody?pageSize=100",
                   investigator.AccessToken))
        {
            custody.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(custody);
            var actions = body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("custodyAction").GetInt32()).ToArray();
            actions.Should().Contain((int)CustodyAction.Created);
            actions.Should().Contain((int)CustodyAction.UploadStarted);
            actions.Should().Contain((int)CustodyAction.UploadCompleted);
            actions.Should().Contain((int)CustodyAction.HashVerified);
            actions.Should().Contain((int)CustodyAction.Downloaded);
        }

        using (var oversizedCustody = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/{accepted.EvidenceId}/custody?pageSize=500",
                   investigator.AccessToken))
        {
            oversizedCustody.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var list = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence?pageSize=100",
                   investigator.AccessToken))
        {
            list.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(list);
            body.GetProperty("totalCount").GetInt32().Should().Be(2);
        }

        using (var foreignList = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence",
                   outsider.AccessToken))
        {
            foreignList.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Abort is uploader-only and removes partial bytes.
        var aborting = await StartUploadAsync(client, investigator.AccessToken, caseId, "abort.raw");
        using (var outsiderAbort = await SendAsync(
                   client,
                   HttpMethod.Delete,
                   $"/api/v1/evidence/uploads/{aborting.SessionId}",
                   outsider.AccessToken))
        {
            outsiderAbort.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var witnessAbort = await SendAsync(
                   client,
                   HttpMethod.Delete,
                   $"/api/v1/evidence/uploads/{aborting.SessionId}",
                   witness.AccessToken))
        {
            witnessAbort.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var abort = await SendAsync(
                   client,
                   HttpMethod.Delete,
                   $"/api/v1/evidence/uploads/{aborting.SessionId}",
                   investigator.AccessToken))
        {
            abort.StatusCode.Should().Be(HttpStatusCode.OK);
            (await TestHttp.ReadJsonAsync(abort)).GetProperty("status").GetInt32().Should().Be(SessionAborted);
        }
    }

    [Fact]
    public async Task Evidence_list_filters_by_server_side_prefix_id_and_type()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Search Supervisor", "evidence-search-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Search Investigator", "evidence-search-investigator@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "Search Outsider", "evidence-search-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Search Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        var createdCase = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Searchable evidence",
            MediumPriority,
            [investigator.UserId]);
        var caseId = createdCase.GetProperty("id").GetInt32();

        var memory = await UploadAsync(
            client, investigator.AccessToken, caseId, PayloadHash, "alpha.raw", MemoryDumpType);
        var other = await UploadAsync(
            client,
            investigator.AccessToken,
            caseId,
            AlternatePayloadHash,
            "beta.mem",
            OtherType,
            AlternatePayload);

        async Task AssertFilteredIdsAsync(string query, params int[] expectedIds)
        {
            using var response = await SendAsync(
                client,
                HttpMethod.Get,
                $"/api/v1/cases/{caseId}/evidence?{query}",
                investigator.AccessToken);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(response);
            body.GetProperty("totalCount").GetInt32().Should().Be(expectedIds.Length);
            body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("id").GetInt32())
                .Should().BeEquivalentTo(expectedIds);
        }

        using (var list = await SendAsync(
                   client, HttpMethod.Get, $"/api/v1/cases/{caseId}/evidence", investigator.AccessToken))
        {
            list.StatusCode.Should().Be(HttpStatusCode.OK);
            (await TestHttp.ReadJsonAsync(list)).GetProperty("totalCount").GetInt32().Should().Be(2);
        }

        // The hard page-size cap and the new query parameters are validated server-side.
        using (var oversized = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence?pageSize=101",
                   investigator.AccessToken))
        {
            oversized.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var longSearch = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence?search={Uri.EscapeDataString(new string('a', 257))}",
                   investigator.AccessToken))
        {
            longSearch.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var invalidType = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence?evidenceType=99",
                   investigator.AccessToken))
        {
            invalidType.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // Display-name prefix search trims the term and is case-insensitive under SQL Server's collation.
        await AssertFilteredIdsAsync($"search={Uri.EscapeDataString("  ALPH  ")}", memory.EvidenceId);

        // SHA-256 prefix search is a prefix lookup, not an infix match.
        await AssertFilteredIdsAsync($"search={AlternatePayloadHash[..12]}", other.EvidenceId);
        await AssertFilteredIdsAsync($"search={Uri.EscapeDataString(AlternatePayloadHash[12..24])}");

        // A fully numeric term also matches the exact evidence id; unknown ids return nothing.
        using (var idSearch = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence?search={other.EvidenceId.ToString(CultureInfo.InvariantCulture)}",
                   investigator.AccessToken))
        {
            idSearch.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(idSearch);
            body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("id").GetInt32())
                .Should().Contain(other.EvidenceId);
        }

        await AssertFilteredIdsAsync("search=999999");

        // Exact type and combined filters narrow the case-scoped result set.
        await AssertFilteredIdsAsync($"evidenceType={OtherType}", other.EvidenceId);
        await AssertFilteredIdsAsync($"evidenceType={MemoryDumpType}", memory.EvidenceId);
        await AssertFilteredIdsAsync($"search=beta&evidenceType={OtherType}", other.EvidenceId);
        await AssertFilteredIdsAsync($"search=beta&evidenceType={MemoryDumpType}");

        // Case scoping and object-level authorization still apply to the new parameters.
        using (var foreignList = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/cases/{caseId}/evidence?search=alpha&evidenceType={MemoryDumpType}",
                   outsider.AccessToken))
        {
            foreignList.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task Raw_dump_deletion_is_authorised_idempotent_and_swept()
    {
        await using var database = await CreateDatabaseAsync();
        if (database is null)
        {
            return;
        }

        using var factory = CreateFactory(database.ConnectionString);
        using var client = CreateSessionClient(factory);

        var supervisor = await AuthFlow.CreateVerifiedUserAsync(
            client, "Deletion Supervisor", "deletion-supervisor@example.test");
        var investigator = await AuthFlow.CreateVerifiedUserAsync(
            client, "Deletion Investigator", "deletion-investigator@example.test");
        var outsider = await AuthFlow.CreateVerifiedUserAsync(
            client, "Deletion Outsider", "deletion-outsider@example.test");

        var workspace = await CreateWorkspaceAsync(client, supervisor.AccessToken, "Deletion Team");
        await AddInvestigatorAsync(client, supervisor.AccessToken, workspace.Id, investigator);

        var createdCase = await CreateCaseAsync(
            client,
            supervisor.AccessToken,
            workspace.Id,
            "Deletion case",
            MediumPriority,
            [investigator.UserId]);
        var caseId = createdCase.GetProperty("id").GetInt32();

        var uploaded = await UploadAsync(client, investigator.AccessToken, caseId, PayloadHash);
        var evidenceId = uploaded.EvidenceId;

        string storagePath;
        await using (var db = database.CreateContext())
        {
            storagePath = (await db.Evidence.AsNoTracking().FirstAsync(item => item.Id == evidenceId)).StoragePath;
        }

        var storage = factory.Services.GetRequiredService<IEvidenceStorage>();
        storage.Exists(storagePath).Should().BeTrue();

        using (var outsiderDelete = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{evidenceId}/raw-dump/deletion",
                   outsider.AccessToken))
        {
            outsiderDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var delete = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{evidenceId}/raw-dump/deletion",
                   investigator.AccessToken))
        {
            delete.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(delete);
            body.GetProperty("outcome").GetInt32().Should().Be(OutcomeSucceeded);
            body.GetProperty("changed").GetBoolean().Should().BeTrue();
            body.GetProperty("method").GetString().Should().Be("FileSystem.Delete");
        }

        storage.Exists(storagePath).Should().BeFalse();

        using (var repeat = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{evidenceId}/raw-dump/deletion",
                   investigator.AccessToken))
        {
            repeat.StatusCode.Should().Be(HttpStatusCode.OK);
            (await TestHttp.ReadJsonAsync(repeat)).GetProperty("changed").GetBoolean().Should().BeFalse();
        }

        using (var download = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/{evidenceId}/download",
                   investigator.AccessToken))
        {
            download.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var verify = await SendAsync(
                   client,
                   HttpMethod.Post,
                   $"/api/v1/evidence/{evidenceId}/verify",
                   investigator.AccessToken))
        {
            verify.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        using (var softDelete = await SendAsync(
                   client,
                   HttpMethod.Delete,
                   $"/api/v1/evidence/{evidenceId}",
                   supervisor.AccessToken))
        {
            softDelete.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await TestHttp.ReadJsonAsync(softDelete);
            body.GetProperty("evidenceStatus").GetInt32().Should().Be(DeletedStatus);
            body.GetProperty("rawDumpAvailable").GetBoolean().Should().BeFalse();
        }

        using (var gone = await SendAsync(
                   client,
                   HttpMethod.Get,
                   $"/api/v1/evidence/{evidenceId}",
                   investigator.AccessToken))
        {
            gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // A terminal analysis run whose raw dump was missed is cleaned by the sweep worker's service.
        var sweepUploaded = await UploadAsync(client, supervisor.AccessToken, caseId, PayloadHash);
        var sweepEvidenceId = sweepUploaded.EvidenceId;

        await using (var db = database.CreateContext())
        {
            db.AnalysisRuns.Add(new AnalysisRun
            {
                EvidenceId = sweepEvidenceId,
                InitiatedByUserId = supervisor.UserId,
                AnalysisRunStatus = AnalysisRunStatus.Completed,
                AttemptNumber = 1,
                VolatilityToolName = "Volatility 3",
                VolatilityToolVersion = "2.0.0",
                NormalizedSchemaVersion = "forensiq.normalized.v1",
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var sweeper = scope.ServiceProvider.GetRequiredService<RawDumpSweeper>();
            var result = await sweeper.SweepAsync(CancellationToken.None, force: true);

            result.RawDumpsProcessed.Should().Be(1);
            result.Skipped.Should().BeFalse();
            result.JobStatus.Should().Be(JobStatus.Completed.ToString());
        }

        await using (var db = database.CreateContext())
        {
            var swept = await db.Evidence.AsNoTracking().FirstAsync(item => item.Id == sweepEvidenceId);
            swept.RawDumpDeletionOutcome.Should().Be(DeletionOutcome.Succeeded);
            swept.RawDumpDeletionMethod.Should().Be("FileSystem.Delete");
            swept.RawDumpDeletedAtUtc.Should().NotBeNull();

            var actions = await db.EvidenceCustodyLogs.AsNoTracking()
                .Where(entry => entry.EvidenceId == sweepEvidenceId)
                .Select(entry => entry.CustodyAction)
                .ToListAsync();
            actions.Should().Contain(CustodyAction.RawDumpDeleted);
        }

        // An unfinished upload that passed its expiry is failed and its partial bytes are removed.
        var expired = await StartUploadAsync(client, investigator.AccessToken, caseId, "expired.raw");
        await using (var db = database.CreateContext())
        {
            var session = await db.UploadSessions.FirstAsync(item => item.Id == expired.SessionId);
            session.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            session.UploadSessionStatus = UploadSessionStatus.Uploading;
            await db.SaveChangesAsync();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var sweeper = scope.ServiceProvider.GetRequiredService<RawDumpSweeper>();
            var result = await sweeper.SweepAsync(CancellationToken.None, force: true);

            result.ExpiredSessions.Should().Be(1);
            result.JobStatus.Should().Be(JobStatus.Completed.ToString());
        }

        await using (var db = database.CreateContext())
        {
            var session = await db.UploadSessions.AsNoTracking()
                .FirstAsync(item => item.Id == expired.SessionId);
            session.UploadSessionStatus.Should().Be(UploadSessionStatus.Expired);

            var evidence = await db.Evidence.AsNoTracking()
                .FirstAsync(item => item.Id == expired.EvidenceId);
            evidence.EvidenceStatus.Should().Be(EvidenceStatus.Failed);
        }
    }

    private static async Task<(int EvidenceId, int SessionId, JsonElement Evidence, JsonElement Session)>
        StartUploadAsync(
            HttpClient client,
            string token,
            int caseId,
            string fileName,
            int evidenceType = MemoryDumpType,
            int? sizeBytes = null)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/cases/{caseId}/evidence/uploads",
            token,
            new
            {
                fileName,
                description = (string?)null,
                sizeBytes = sizeBytes ?? Payload.Length,
                chunkSizeBytes = 6,
                totalChunks = 2,
                evidenceType,
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await TestHttp.ReadJsonAsync(response);
        var evidence = body.GetProperty("evidence");
        var session = body.GetProperty("session");

        return (
            evidence.GetProperty("id").GetInt32(),
            session.GetProperty("id").GetInt32(),
            evidence.Clone(),
            session.Clone());
    }

    private static async Task<(int EvidenceId, int SessionId, JsonElement Evidence, JsonElement Session)>
        UploadAsync(
            HttpClient client,
            string token,
            int caseId,
            string clientHash,
            string fileName = "memory.raw",
            int evidenceType = MemoryDumpType,
            byte[]? payload = null)
    {
        var bytes = payload ?? Payload;
        var started = await StartUploadAsync(
            client, token, caseId, fileName, evidenceType, bytes.Length);

        using (var first = await SendChunkAsync(client, token, started.SessionId, 0, bytes[..6]))
        {
            first.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using (var second = await SendChunkAsync(client, token, started.SessionId, 1, bytes[6..]))
        {
            second.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var complete = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/evidence/uploads/{started.SessionId}/complete",
            token,
            new { clientSha256 = clientHash });

        complete.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await TestHttp.ReadJsonAsync(complete);

        return (
            started.EvidenceId,
            started.SessionId,
            body.GetProperty("evidence").Clone(),
            body.GetProperty("session").Clone());
    }

    private static async Task<HttpResponseMessage> SendChunkAsync(
        HttpClient client,
        string? token,
        int sessionId,
        int index,
        byte[] bytes)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(index.ToString(CultureInfo.InvariantCulture)), "index");

        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(file, "chunk", "part.bin");

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/evidence/uploads/" + sessionId.ToString(CultureInfo.InvariantCulture) + "/chunks")
        {
            Content = content,
        };
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.UseBearer(token);
        }

        return await client.SendAsync(request);
    }

    private async Task<TestDatabase?> CreateDatabaseAsync()
    {
        var database = await TestDatabase.CreateAsync();
        if (database is null)
        {
            _output.WriteLine(
                "Skipped: set FORENSIQ_TEST_SQLSERVER_CONNECTION to run SQL Server evidence tests.");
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
            "/api/v1/workspaces/" + workspaceId.ToString(CultureInfo.InvariantCulture) + "/invitations",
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
        int[] assigneeIds)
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
                referenceNumber = (string?)null,
                priority,
                tags = Phase5Tags,
                assigneeIds,
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await TestHttp.ReadJsonAsync(response);
        return body.GetProperty("case").Clone();
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? accessToken,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            request.UseBearer(accessToken);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }
}
