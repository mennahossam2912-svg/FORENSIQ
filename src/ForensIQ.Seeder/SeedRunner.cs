using System.Globalization;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ForensIQ.Seeder;

/// <summary>
/// Creates the documented demo workspace. The seeder is idempotent: if the demo supervisor account
/// already exists it exits without touching existing data. It never runs from API startup.
/// </summary>
internal static class SeedRunner
{
    public const string SupervisorEmail = "supervisor@forensiq.local";
    public const string InvestigatorEmail = "investigator@forensiq.local";
    public const string AnalystEmail = "analyst@forensiq.local";
    public const string DemoPassword = "ForensIQ!Demo2026";

    private const string DemoWorkspaceName = "ForensIQ Demo Lab";

    public static async Task<int> RunAsync(
        AppDbContext db,
        IEvidenceStorage storage,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(output);

        var alreadySeeded = await db.Users
            .AnyAsync(user => user.Email == SupervisorEmail, cancellationToken)
            .ConfigureAwait(false);

        if (alreadySeeded)
        {
            await output.WriteLineAsync("Demo data already present; nothing was changed.").ConfigureAwait(false);
            return 0;
        }

        var now = DateTime.UtcNow;
        var passwordHasher = new PasswordHasher<User>();

        var supervisor = CreateUser("Sarah Hassan", SupervisorEmail, passwordHasher, now.AddDays(-30), now.AddHours(-2));
        var investigator = CreateUser("Omar Khaled", InvestigatorEmail, passwordHasher, now.AddDays(-28), now.AddHours(-5));
        var analyst = CreateUser("Lina Farah", AnalystEmail, passwordHasher, now.AddDays(-25), now.AddHours(-9));

        db.Users.AddRange(supervisor, investigator, analyst);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var supervisorPersonal = CreateWorkspace("Sarah Hassan", WorkspaceType.Personal, supervisor.Id, now.AddDays(-30));
        var investigatorPersonal = CreateWorkspace("Omar Khaled", WorkspaceType.Personal, investigator.Id, now.AddDays(-28));
        var analystPersonal = CreateWorkspace("Lina Farah", WorkspaceType.Personal, analyst.Id, now.AddDays(-25));
        var team = CreateWorkspace(DemoWorkspaceName, WorkspaceType.Team, supervisor.Id, now.AddDays(-27));

        db.Workspaces.AddRange(supervisorPersonal, investigatorPersonal, analystPersonal, team);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.WorkspaceMembers.AddRange(
            CreateMember(supervisorPersonal.Id, supervisor.Id, WorkspaceRole.Supervisor, null, now.AddDays(-30)),
            CreateMember(investigatorPersonal.Id, investigator.Id, WorkspaceRole.Supervisor, null, now.AddDays(-28)),
            CreateMember(analystPersonal.Id, analyst.Id, WorkspaceRole.Supervisor, null, now.AddDays(-25)),
            CreateMember(team.Id, supervisor.Id, WorkspaceRole.Supervisor, null, now.AddDays(-27)),
            CreateMember(team.Id, investigator.Id, WorkspaceRole.Investigator, supervisor.Id, now.AddDays(-26)),
            CreateMember(team.Id, analyst.Id, WorkspaceRole.Investigator, supervisor.Id, now.AddDays(-24)));

        db.WorkspaceInvitations.Add(new WorkspaceInvitation
        {
            WorkspaceId = team.Id,
            Email = "new.analyst@forensiq.local",
            Role = WorkspaceRole.Investigator,
            TokenHash = HashToken("seed-invitation-new-analyst"),
            InvitedByUserId = supervisor.Id,
            CreatedAtUtc = now.AddHours(-3),
            ExpiresAtUtc = now.AddDays(4),
        });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var caseA = CreateCase(
            team.Id, "CASE-2026-001", "Ransomware staging on finance workstation",
            "Encryptor staging activity on a finance workstation; a memory image was acquired for triage.",
            "FIN-2026-014", "[\"ransomware\",\"finance\"]",
            CaseStatus.InProgress, CasePriority.High, supervisor.Id, now.AddDays(-3), now.AddHours(-2));
        var caseB = CreateCase(
            team.Id, "CASE-2026-002", "Phishing document execution on HR laptop",
            "A user opened a suspicious invoice attachment from an external sender.",
            "HR-2026-007", "[\"phishing\",\"hr\"]",
            CaseStatus.Open, CasePriority.Medium, supervisor.Id, now.AddDays(-2), now.AddHours(-6));
        var caseC = CreateCase(
            team.Id, "CASE-2026-003", "Credential dumping suspicion on domain controller",
            "EDR alerted on LSASS access patterns on a domain controller.",
            "DC-2026-003", "[\"domain-controller\",\"credentials\"]",
            CaseStatus.UnderReview, CasePriority.Critical, supervisor.Id, now.AddDays(-5), now.AddHours(-11));
        var caseD = CreateCase(
            team.Id, "CASE-2026-004", "Unauthorized tooling on developer workstation",
            "Developer installed an unsanctioned memory inspection tool. Low-risk policy case.",
            "DEV-2026-020", "[\"tooling\",\"policy\"]",
            CaseStatus.Closed, CasePriority.Low, supervisor.Id, now.AddDays(-12), now.AddDays(-7));
        var caseE = CreateCase(
            team.Id, "CASE-2026-005", "Data exfiltration attempt - marketing laptop",
            "Archived case: suspicious upload traffic was traced to a sanctioned backup tool.",
            "MKT-2025-119", "[\"exfiltration\",\"archive\"]",
            CaseStatus.Archived, CasePriority.Medium, supervisor.Id, now.AddDays(-40), now.AddDays(-20));
        var caseF = CreateCase(
            team.Id, "CASE-2026-006", "Malware triage - reception PC",
            "Triage queue for a reception workstation with multiple evidence states and one failed analysis.",
            "REC-2026-002", "[\"triage\",\"malware\"]",
            CaseStatus.InProgress, CasePriority.High, supervisor.Id, now.AddDays(-1), now.AddMinutes(-30));

        db.Cases.AddRange(caseA, caseB, caseC, caseD, caseE, caseF);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.CaseAssignments.AddRange(
            CreateAssignment(caseA.Id, investigator.Id, supervisor.Id, now.AddDays(-3).AddHours(1), "Primary investigator for triage."),
            CreateAssignment(caseC.Id, investigator.Id, supervisor.Id, now.AddDays(-5).AddHours(2), "Credential-access specialist."),
            CreateAssignment(caseD.Id, analyst.Id, supervisor.Id, now.AddDays(-12).AddHours(3), "Policy review owner."),
            CreateAssignment(caseE.Id, investigator.Id, supervisor.Id, now.AddDays(-40).AddHours(4), "Archived after review."),
            CreateAssignment(caseF.Id, investigator.Id, supervisor.Id, now.AddDays(-1).AddHours(1), "Reception triage."));

        var investigationA = CreateInvestigation(caseA.Id, investigator.Id, now.AddDays(-3).AddHours(2), now.AddHours(-2));
        var investigationC = CreateInvestigation(caseC.Id, investigator.Id, now.AddDays(-5).AddHours(3), now.AddHours(-11));
        var investigationD = CreateInvestigation(caseD.Id, analyst.Id, now.AddDays(-12).AddHours(4), now.AddDays(-7));
        var investigationE = CreateInvestigation(caseE.Id, investigator.Id, now.AddDays(-40).AddHours(5), now.AddDays(-20));
        var investigationF = CreateInvestigation(caseF.Id, investigator.Id, now.AddDays(-1).AddHours(2), now.AddMinutes(-30));

        db.Investigations.AddRange(investigationA, investigationC, investigationD, investigationE, investigationF);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.InvestigationNotes.AddRange(
            new InvestigationNote
            {
                InvestigationId = investigationA.Id,
                AuthorUserId = investigator.Id,
                Content = "Verify the suspicious process tree against the retained Volatility output.",
                CreatedAtUtc = now.AddHours(-4),
                UpdatedAtUtc = now.AddHours(-4),
            },
            new InvestigationNote
            {
                InvestigationId = investigationC.Id,
                AuthorUserId = investigator.Id,
                Content = "LSASS access was blocked by EDR; confirm whether memory acquisition completed cleanly.",
                CreatedAtUtc = now.AddHours(-12),
                UpdatedAtUtc = now.AddHours(-12),
            },
            new InvestigationNote
            {
                InvestigationId = investigationF.Id,
                AuthorUserId = investigator.Id,
                Content = "One upload is still in progress and one analysis failed during Volatility execution.",
                CreatedAtUtc = now.AddMinutes(-45),
                UpdatedAtUtc = now.AddMinutes(-45),
            });

        var syntheticHash = HashToken("ForensIQ synthetic demo memory image v1 (not a real memory dump)");
        var rawDeletedMethod = "LocalFileDelete";
        var rawDeletedVerification = "Verified absent from the evidence storage root after the analysis run ended.";
        var rawDeletedAtUtc = now.AddHours(-2).AddMinutes(-30);

        var evidenceA = CreateEvidence(
            caseA.Id, investigator.Id, "finance-ws01.raw", "seed-finance-ws01.raw",
            "evidence/2026/seed-finance-ws01.raw", EvidenceStatus.Verified, 536_870_912, syntheticHash,
            "Primary workstation memory image captured after the encryptor alert.",
            now.AddDays(-3).AddHours(3), rawDeletedAtUtc, DeletionOutcome.Succeeded,
            rawDeletedMethod, rawDeletedVerification);
        var evidenceB = CreateEvidence(
            caseB.Id, supervisor.Id, "hr-laptop.dmp", "seed-hr-laptop.dmp",
            "evidence/2026/seed-hr-laptop.dmp", EvidenceStatus.Uploaded, 268_435_456, HashToken("seed-hr-laptop"),
            "Awaiting analysis scheduling.",
            now.AddDays(-2).AddHours(4), null, DeletionOutcome.NotRequested, null, null);
        var evidenceC = CreateEvidence(
            caseC.Id, investigator.Id, "dc01.raw", "seed-dc01.raw",
            "evidence/2026/seed-dc01.raw", EvidenceStatus.Verified, 1_073_741_824, HashToken("seed-dc01"),
            "Domain controller image; two plugins produced warnings.",
            now.AddDays(-5).AddHours(5), rawDeletedAtUtc, DeletionOutcome.Succeeded,
            rawDeletedMethod, rawDeletedVerification);
        var evidenceD = CreateEvidence(
            caseD.Id, analyst.Id, "dev-ws.mem", "seed-dev-ws.mem",
            "evidence/2026/seed-dev-ws.mem", EvidenceStatus.Verified, 402_653_184, HashToken("seed-dev-ws"),
            "Policy check complete; no malicious artefacts confirmed.",
            now.AddDays(-12).AddHours(6), null, DeletionOutcome.NotRequested, null, null);
        var evidenceE = CreateEvidence(
            caseE.Id, investigator.Id, "marketing.raw", "seed-marketing.raw",
            "evidence/2026/seed-marketing.raw", EvidenceStatus.Deleted, 805_306_368, HashToken("seed-marketing"),
            "Archived case evidence record; raw dump deleted after processing.",
            now.AddDays(-40).AddHours(7), now.AddDays(-39), DeletionOutcome.Succeeded,
            rawDeletedMethod, rawDeletedVerification);
        var evidenceF1 = CreateEvidence(
            caseF.Id, investigator.Id, "reception-upload.raw", "seed-reception-upload.raw",
            "evidence/2026/seed-reception-upload.raw", EvidenceStatus.Uploading, 644_245_094, string.Empty,
            "Upload in progress; resumable session paused by the investigator.",
            now.AddMinutes(-40), null, DeletionOutcome.NotRequested, null, null);
        var evidenceF2 = CreateEvidence(
            caseF.Id, investigator.Id, "queued-evidence.raw", "seed-queued-evidence.raw",
            "evidence/2026/seed-queued-evidence.raw", EvidenceStatus.Created, 0, string.Empty,
            "Evidence record created; upload has not started yet.",
            now.AddMinutes(-20), null, DeletionOutcome.NotRequested, null, null);
        var evidenceF3 = CreateEvidence(
            caseF.Id, supervisor.Id, "corrupt-image.raw", "seed-corrupt-image.raw",
            "evidence/2026/seed-corrupt-image.raw", EvidenceStatus.Rejected, 12_582_912, HashToken("seed-corrupt"),
            "Rejected: file failed the memory-image sanity check.",
            now.AddMinutes(-55), null, DeletionOutcome.NotRequested, null, null);
        var evidenceF4 = CreateEvidence(
            caseF.Id, investigator.Id, "deleted-state-evidence.raw", "seed-deleted-state.raw",
            "evidence/2026/seed-deleted-state.raw", EvidenceStatus.Deleted, 33_554_432, HashToken("seed-deleted-state"),
            "Deleted evidence lifecycle state retained for UI state coverage.",
            now.AddMinutes(-70), now.AddMinutes(-60), DeletionOutcome.Succeeded,
            rawDeletedMethod, rawDeletedVerification);

        var evidenceF5 = CreateEvidence(
            caseF.Id, investigator.Id, "failed-analysis.raw", "seed-failed-analysis.raw",
            "evidence/2026/seed-failed-analysis.raw", EvidenceStatus.Failed, 356_515_840, HashToken("seed-failed"),
            "Volatility execution failed; a fresh upload is required for another attempt.",
            now.AddHours(-3), now.AddHours(-1), DeletionOutcome.Succeeded,
            rawDeletedMethod, rawDeletedVerification);
        var evidenceF6 = CreateEvidence(
            caseF.Id, investigator.Id, "running-analysis.raw", "seed-running-analysis.raw",
            "evidence/2026/seed-running-analysis.raw", EvidenceStatus.Verified, 469_762_048, HashToken("seed-running"),
            "Analysis currently running.",
            now.AddHours(-2), null, DeletionOutcome.NotRequested, null, null);

        db.Evidence.AddRange(
            evidenceA, evidenceB, evidenceC, evidenceD, evidenceE,
            evidenceF1, evidenceF2, evidenceF3, evidenceF4, evidenceF5, evidenceF6);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.UploadSessions.AddRange(
            CreateUploadSession(evidenceA.Id, investigator.Id, UploadSessionStatus.Completed, 64, 536_870_912, 536_870_912, "[0,63]", now.AddDays(-3).AddHours(3), now.AddDays(-3).AddHours(3)),
            CreateUploadSession(evidenceF1.Id, investigator.Id, UploadSessionStatus.Paused, 32, 644_245_094, 402_653_184, "[0,20]", now.AddMinutes(-40), now.AddMinutes(-12)),
            CreateUploadSession(evidenceF3.Id, supervisor.Id, UploadSessionStatus.Rejected, 16, 12_582_912, 12_582_912, "[0,3]", now.AddMinutes(-55), now.AddMinutes(-55)));

        var runA = CreateRun(
            evidenceA.Id, investigator.Id, AnalysisRunStatus.Completed, 1, AnalysisStage.Completion,
            now.AddDays(-3).AddHours(4), now.AddHours(-2).AddMinutes(-40), 78, 81,
            rawDeletedAtUtc, DeletionOutcome.Succeeded, rawDeletedMethod, rawDeletedVerification, null);
        var runB = CreateRun(
            evidenceB.Id, supervisor.Id, AnalysisRunStatus.Queued, 1, null,
            now.AddDays(-2).AddHours(4), null, null, null,
            null, DeletionOutcome.NotRequested, null, null, null);
        var runC = CreateRun(
            evidenceC.Id, investigator.Id, AnalysisRunStatus.CompletedWithWarnings, 1, AnalysisStage.Completion,
            now.AddDays(-5).AddHours(6), now.AddHours(-11), 71, 69,
            rawDeletedAtUtc, DeletionOutcome.Succeeded, rawDeletedMethod, rawDeletedVerification, null);
        var runD = CreateRun(
            evidenceD.Id, analyst.Id, AnalysisRunStatus.Completed, 1, AnalysisStage.Completion,
            now.AddDays(-12).AddHours(7), now.AddDays(-7), 22, null,
            null, DeletionOutcome.NotRequested, null, null, null);
        var runE = CreateRun(
            evidenceE.Id, investigator.Id, AnalysisRunStatus.Completed, 1, AnalysisStage.Completion,
            now.AddDays(-40).AddHours(8), now.AddDays(-39), 35, 33,
            now.AddDays(-39), DeletionOutcome.Succeeded, rawDeletedMethod, rawDeletedVerification, null);
        var runF1 = CreateRun(
            evidenceF5.Id, investigator.Id, AnalysisRunStatus.Failed, 1, AnalysisStage.VolatilityAnalysis,
            now.AddHours(-3), now.AddHours(-1), null, null,
            now.AddHours(-1), DeletionOutcome.Succeeded, rawDeletedMethod, rawDeletedVerification,
            "Volatility exited with code 1: unable to determine the memory profile.");
        var runF2 = CreateRun(
            evidenceF6.Id, investigator.Id, AnalysisRunStatus.Running, 1, AnalysisStage.VolatilityAnalysis,
            now.AddHours(-2), null, null, null,
            null, DeletionOutcome.NotRequested, null, null, null);

        db.AnalysisRuns.AddRange(runA, runB, runC, runD, runE, runF1, runF2);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        AddCompletedStages(db, runA.Id, now.AddDays(-3).AddHours(4), now.AddHours(-2).AddMinutes(-40));
        AddPendingStages(db, runB.Id, now.AddDays(-2).AddHours(4));
        AddCompletedStages(db, runC.Id, now.AddDays(-5).AddHours(6), now.AddHours(-11));
        AddCompletedStages(db, runD.Id, now.AddDays(-12).AddHours(7), now.AddDays(-7));
        AddCompletedStages(db, runE.Id, now.AddDays(-40).AddHours(8), now.AddDays(-39));

        db.AnalysisStageEvents.AddRange(
            CreateStageEvent(runF1.Id, AnalysisStage.EvidenceValidation, AnalysisStageStatus.Completed, now.AddHours(-3), now.AddHours(-3).AddMinutes(4), null),
            CreateStageEvent(runF1.Id, AnalysisStage.VolatilityAnalysis, AnalysisStageStatus.Failed, now.AddHours(-3).AddMinutes(4), now.AddHours(-1), "Volatility exited with code 1: unable to determine the memory profile."),
            CreateStageEvent(runF1.Id, AnalysisStage.ArtifactExtraction, AnalysisStageStatus.Skipped, null, null, "Skipped because Volatility analysis failed."),
            CreateStageEvent(runF1.Id, AnalysisStage.ResultNormalization, AnalysisStageStatus.Skipped, null, null, "Skipped because Volatility analysis failed."),
            CreateStageEvent(runF1.Id, AnalysisStage.Completion, AnalysisStageStatus.Skipped, null, null, "Run failed."),
            CreateStageEvent(runF2.Id, AnalysisStage.EvidenceValidation, AnalysisStageStatus.Completed, now.AddHours(-2), now.AddHours(-2).AddMinutes(3), null),
            CreateStageEvent(runF2.Id, AnalysisStage.VolatilityAnalysis, AnalysisStageStatus.Running, now.AddHours(-2).AddMinutes(3), null, null),
            CreateStageEvent(runF2.Id, AnalysisStage.ArtifactExtraction, AnalysisStageStatus.Pending, null, null, null),
            CreateStageEvent(runF2.Id, AnalysisStage.ResultNormalization, AnalysisStageStatus.Pending, null, null, null),
            CreateStageEvent(runF2.Id, AnalysisStage.Completion, AnalysisStageStatus.Pending, null, null, null));

        AddPluginRun(db, runA.Id, "windows.pslist", PluginRunStatus.Completed, 182, 240, now);
        AddPluginRun(db, runA.Id, "windows.pstree", PluginRunStatus.Completed, 181, 210, now);
        AddPluginRun(db, runA.Id, "windows.netscan", PluginRunStatus.Completed, 91, 190, now);
        AddPluginRun(db, runA.Id, "windows.malfind", PluginRunStatus.Completed, 6, 320, now);
        AddPluginRun(db, runA.Id, "windows.cmdline", PluginRunStatus.Failed, 1, 120, now.AddMinutes(1));
        AddPluginRun(db, runC.Id, "windows.pslist", PluginRunStatus.Completed, 214, 260, now);
        AddPluginRun(db, runC.Id, "windows.hashdump", PluginRunStatus.Failed, 1, 480, now.AddMinutes(1));
        AddPluginRun(db, runC.Id, "windows.lsadump", PluginRunStatus.TimedOut, null, 30_000, now.AddMinutes(2));
        AddPluginRun(db, runF2.Id, "windows.pslist", PluginRunStatus.Completed, 150, 230, now);
        AddPluginRun(db, runF2.Id, "windows.netscan", PluginRunStatus.Running, null, null, now);
        AddPluginRun(db, runB.Id, "windows.pslist", PluginRunStatus.Pending, null, null, now);

        var normalizedJson =
            "{\"schemaVersion\":\"forensiq.normalized.v1\",\"artifacts\":["
            + "{\"stableId\":\"proc-4120\",\"type\":\"Process\",\"name\":\"invoice_2026.exe\"},"
            + "{\"stableId\":\"conn-4120-01\",\"type\":\"NetworkConnection\",\"name\":\"10.10.4.21:443\"}]}";
        var normalizedBytes = System.Text.Encoding.UTF8.GetBytes(normalizedJson);
        const string normalizedPath = "analysis/2026/CASE-2026-001/run-1/normalized.json";

        await using (var stream = await storage.OpenWriteAsync(normalizedPath, cancellationToken).ConfigureAwait(false))
        {
            await stream.WriteAsync(normalizedBytes, cancellationToken).ConfigureAwait(false);
        }

        db.AnalysisOutputs.AddRange(
            new AnalysisOutput
            {
                AnalysisRunId = runA.Id,
                OutputFormat = AnalysisOutputFormat.NormalizedV1,
                SchemaVersion = "forensiq.normalized.v1",
                StoragePath = normalizedPath,
                Sha256 = HashBytes(normalizedBytes),
                SizeBytes = normalizedBytes.Length,
                IsRetained = true,
                GeneratedAtUtc = now.AddHours(-2).AddMinutes(-50),
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-50),
            },
            new AnalysisOutput
            {
                AnalysisRunId = runC.Id,
                OutputFormat = AnalysisOutputFormat.NormalizedV1,
                SchemaVersion = "forensiq.normalized.v1",
                StoragePath = "analysis/2026/CASE-2026-003/run-1/normalized.json",
                Sha256 = HashToken("seed-dc01-normalized"),
                SizeBytes = 2048,
                IsRetained = true,
                GeneratedAtUtc = now.AddHours(-11),
                CreatedAtUtc = now.AddHours(-11),
            });

        db.NormalizedArtifacts.AddRange(
            new NormalizedArtifact
            {
                AnalysisRunId = runA.Id,
                StableId = "proc-4120",
                ArtifactType = NormalizedArtifactType.Process,
                Name = "invoice_2026.exe",
                OccurredAtUtc = now.AddDays(-3).AddHours(2),
                DataJson = "{\"pid\":4120,\"ppid\":980,\"path\":\"C:\\\\Users\\\\Public\\\\invoice_2026.exe\"}",
                IsSuspicious = true,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-50),
            },
            new NormalizedArtifact
            {
                AnalysisRunId = runA.Id,
                StableId = "conn-4120-01",
                ArtifactType = NormalizedArtifactType.NetworkConnection,
                Name = "10.10.4.21:443",
                OccurredAtUtc = now.AddDays(-3).AddHours(2),
                DataJson = "{\"pid\":4120,\"remoteAddress\":\"10.10.4.21\",\"remotePort\":443,\"state\":\"ESTABLISHED\"}",
                IsSuspicious = true,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-50),
            },
            new NormalizedArtifact
            {
                AnalysisRunId = runA.Id,
                StableId = "svc-2381",
                ArtifactType = NormalizedArtifactType.Service,
                Name = "WinDefendTriage",
                OccurredAtUtc = now.AddDays(-3).AddHours(1),
                DataJson = "{\"name\":\"WinDefendTriage\",\"state\":\"RUNNING\",\"binaryPath\":\"C:\\\\Windows\\\\Temp\\\\svc.exe\"}",
                IsSuspicious = true,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-50),
            });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var confirmedFinding = CreateFinding(
            investigationA.Id, runA.Id, "Suspicious process spawned from a world-writable directory",
            "invoice_2026.exe ran from C:\\Users\\Public and opened an outbound TLS connection. The parent process is explorer.exe, consistent with a phishing execution chain.",
            "Execution", FindingSeverity.High, 82, 86, 80, VerificationStatus.Confirmed,
            "T1204.002", "Execution", "exec-public-dir-invoice-2026", supervisor.Id, now.AddHours(-2),
            "Confirmed against retained pslist and netscan output.", now.AddHours(-2).AddMinutes(-45));
        var pendingFinding = CreateFinding(
            investigationA.Id, runA.Id, "Unexpected service binary under Windows\\Temp",
            "WinDefendTriage points at C:\\Windows\\Temp\\svc.exe, which is not a standard service location. AI confidence is moderate; human review is required.",
            "Persistence", FindingSeverity.Medium, 64, 61, 58, VerificationStatus.Pending,
            "T1543.003", "Persistence", "service-win-temp-svc", null, null,
            null, now.AddHours(-2).AddMinutes(-44));
        var warningFinding = CreateFinding(
            investigationC.Id, runC.Id, "Credential-access tooling attempted LSASS access",
            "windows.hashdump and windows.lsadump failed or timed out while LSASS access was blocked. The attempt itself is suspicious and requires review.",
            "Credential Access", FindingSeverity.Critical, 88, 74, 84, VerificationStatus.Pending,
            "T1003.001", "Credential Access", "lsass-access-dc01", null, null,
            null, now.AddHours(-11));
        var lowFinding = CreateFinding(
            investigationD.Id, runD.Id, "Unsigned forensic tool installed by developer",
            "The developer installed an unsigned memory inspection utility. No malicious artefacts were observed; policy follow-up only.",
            "Policy", FindingSeverity.Low, 18, 12, 16, VerificationStatus.Confirmed,
            null, null, "unsigned-tool-dev-ws", supervisor.Id, now.AddDays(-7),
            "Reviewed and closed as a policy case.", now.AddDays(-7));

        db.ForensicFindings.AddRange(confirmedFinding, pendingFinding, warningFinding, lowFinding);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.FindingEvidence.AddRange(
            CreateFindingEvidence(confirmedFinding.Id, evidenceA.Id, "proc-4120", now.AddHours(-2).AddMinutes(-45)),
            CreateFindingEvidence(pendingFinding.Id, evidenceA.Id, "svc-2381", now.AddHours(-2).AddMinutes(-44)),
            CreateFindingEvidence(warningFinding.Id, evidenceC.Id, "proc-3311", now.AddHours(-11)),
            CreateFindingEvidence(lowFinding.Id, evidenceD.Id, "proc-8871", now.AddDays(-7)));

        db.ScoreVersions.AddRange(
            new ScoreVersion
            {
                AnalysisRunId = runA.Id,
                ForensicFindingId = null,
                Version = "score-v1",
                DeterministicScore = 78,
                AiConfidence = 86,
                BlendedScore = 81,
                BreakdownJson = "{\"deterministic\":78,\"aiConfidence\":86,\"weight\":0.65}",
                IsCurrent = true,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-40),
            },
            new ScoreVersion
            {
                AnalysisRunId = runC.Id,
                ForensicFindingId = null,
                Version = "score-v1",
                DeterministicScore = 71,
                AiConfidence = 74,
                BlendedScore = 69,
                BreakdownJson = "{\"deterministic\":71,\"aiConfidence\":74,\"weight\":0.65}",
                IsCurrent = true,
                CreatedAtUtc = now.AddHours(-11),
            });

        db.IocItems.AddRange(
            new IocItem
            {
                InvestigationId = investigationA.Id,
                IocType = IocType.Hash,
                Value = syntheticHash,
                NormalizedValue = syntheticHash,
                Description = "Synthetic image hash used by the demo evidence row.",
                IsMalicious = false,
                CreatedByUserId = investigator.Id,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-35),
            },
            new IocItem
            {
                InvestigationId = investigationA.Id,
                IocType = IocType.FilePath,
                Value = "C:\\Users\\Public\\invoice_2026.exe",
                NormalizedValue = "c:\\users\\public\\invoice_2026.exe",
                Description = "Executable staged in a world-writable directory.",
                IsMalicious = true,
                CreatedByUserId = investigator.Id,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-35),
            },
            new IocItem
            {
                InvestigationId = investigationA.Id,
                IocType = IocType.IpAddress,
                Value = "10.10.4.21",
                NormalizedValue = "10.10.4.21",
                Description = "Destination of the suspicious outbound TLS connection.",
                IsMalicious = true,
                CreatedByUserId = investigator.Id,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-35),
            });

        var timeline = new Timeline
        {
            InvestigationId = investigationA.Id,
            Version = "timeline-v1",
            CreatedByUserId = investigator.Id,
            GeneratedAtUtc = now.AddHours(-2).AddMinutes(-30),
            CreatedAtUtc = now.AddHours(-2).AddMinutes(-30),
            UpdatedAtUtc = now.AddHours(-2).AddMinutes(-30),
        };

        db.Timelines.Add(timeline);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.TimelineEvents.AddRange(
            CreateTimelineEvent(
                timeline.Id, confirmedFinding.Id, TimelineEventType.ProcessStart,
                now.AddDays(-3).AddHours(2), "invoice_2026.exe started from C:\\Users\\Public",
                "Parent explorer.exe; user context FINANCE\\a.hassan.", true, "T1204.002", "proc-4120", 1, now),
            CreateTimelineEvent(
                timeline.Id, confirmedFinding.Id, TimelineEventType.NetworkConnection,
                now.AddDays(-3).AddHours(2).AddMinutes(1), "Outbound TLS connection to 10.10.4.21:443",
                "Connection owned by pid 4120 and still established at acquisition time.", true, "T1071.001", "conn-4120-01", 2, now),
            CreateTimelineEvent(
                timeline.Id, pendingFinding.Id, TimelineEventType.ServiceActivity,
                now.AddDays(-3).AddHours(1), "WinDefendTriage service created",
                "Service binary resolves to C:\\Windows\\Temp\\svc.exe.", true, "T1543.003", "svc-2381", 3, now));

        var conversation = new AiConversation
        {
            CaseId = caseA.Id,
            InvestigationId = investigationA.Id,
            UserId = investigator.Id,
            Title = "Triage questions for CASE-2026-001",
            AiConversationStatus = AiConversationStatus.Active,
            Provider = "mock",
            Model = "mock-ai-1",
            CreatedAtUtc = now.AddHours(-2).AddMinutes(-20),
            UpdatedAtUtc = now.AddHours(-2).AddMinutes(-10),
        };

        db.AiConversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var question = "Which finding should I verify first?";
        var answer =
            "Start with the public-directory execution finding because it has both process and network "
            + "evidence. The service finding is still pending human review.";

        db.AiMessages.AddRange(
            new AiMessage
            {
                AiConversationId = conversation.Id,
                AiMessageRole = AiMessageRole.User,
                SequenceNumber = 1,
                Content = question,
                ContentHash = HashToken(question),
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-19),
            },
            new AiMessage
            {
                AiConversationId = conversation.Id,
                AiMessageRole = AiMessageRole.Assistant,
                SequenceNumber = 2,
                Content = answer,
                ContentHash = HashToken(answer),
                EvidenceReferencesJson = "[\"proc-4120\",\"conn-4120-01\"]",
                ProviderRequestId = "mock-req-0001",
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-18),
            });

        db.AiOutboxRequests.Add(new AiOutboxRequest
        {
            AnalysisRunId = runA.Id,
            IdempotencyKey = "seed-analysis-1",
            AiOutboxStatus = AiOutboxStatus.Completed,
            AttemptCount = 1,
            ContractVersion = "forensiq.ai.v1",
            RequestHash = HashToken("seed-ai-request"),
            RequestJson = "{\"analysisRunId\":1,\"schemaVersion\":\"forensiq.normalized.v1\"}",
            ResponseJson = "{\"provider\":\"mock\",\"findings\":2}",
            ResponseHash = HashToken("seed-ai-response"),
            CreatedAtUtc = now.AddHours(-2).AddMinutes(-49),
            UpdatedAtUtc = now.AddHours(-2).AddMinutes(-46),
            CompletedAtUtc = now.AddHours(-2).AddMinutes(-46),
        });

        db.JobRecords.AddRange(
            CreateJob(team.Id, JobType.VolatilityAnalysis, JobStatus.Completed, 10, "seed-analysis-run-1", "{\"analysisRunId\":1}", 1, now.AddDays(-3).AddHours(4), now.AddDays(-3).AddHours(4), now.AddHours(-2).AddMinutes(-40), null),
            CreateJob(team.Id, JobType.VolatilityAnalysis, JobStatus.Queued, 5, "seed-analysis-run-2", "{\"analysisRunId\":2}", 0, now.AddDays(-2).AddHours(4), null, null, null),
            CreateJob(team.Id, JobType.VolatilityAnalysis, JobStatus.Running, 8, "seed-analysis-run-7", "{\"analysisRunId\":7}", 1, now.AddHours(-2), now.AddHours(-2), null, null),
            CreateJob(team.Id, JobType.VolatilityAnalysis, JobStatus.Failed, 9, "seed-analysis-run-6", "{\"analysisRunId\":6}", 3, now.AddHours(-3), now.AddHours(-3), now.AddHours(-1), "Volatility exited with code 1."));

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var report = new Report
        {
            InvestigationId = investigationA.Id,
            ReportType = ReportType.Technical,
            Title = "Technical report - CASE-2026-001",
            ReportStatus = ReportStatus.Generated,
            GeneratedByUserId = investigator.Id,
            GeneratedAtUtc = now.AddHours(-1),
            LatestVersionNumber = 1,
            CreatedAtUtc = now.AddHours(-1),
            UpdatedAtUtc = now.AddHours(-1),
        };

        db.Reports.Add(report);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        QuestPDF.Settings.License = LicenseType.Community;
        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(text => text.FontSize(11));

                page.Header().Text("ForensIQ demo technical report").SemiBold().FontSize(18);
                page.Content().PaddingVertical(12).Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Text($"Case: {caseA.CaseNumber}").SemiBold();
                    column.Item().Text(caseA.Title);
                    column.Item().Text("Synthetic demo content generated by the seeder. Not a real forensic report.");
                    column.Item().Text("Confirmed findings: 1. Pending findings: 1.");
                });
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("ForensIQ prototype - ");
                    text.Span(now.ToString("u", CultureInfo.InvariantCulture));
                });
            });
        }).GeneratePdf();

        const string reportPath = "reports/2026/CASE-2026-001/technical-v1.pdf";
        await using (var reportStream = await storage.OpenWriteAsync(reportPath, cancellationToken).ConfigureAwait(false))
        {
            await reportStream.WriteAsync(pdfBytes, cancellationToken).ConfigureAwait(false);
        }

        var reportVersion = new ReportVersion
        {
            ReportId = report.Id,
            VersionNumber = 1,
            ReportStatus = ReportStatus.Generated,
            StoragePath = reportPath,
            Sha256 = HashBytes(pdfBytes),
            SizeBytes = pdfBytes.Length,
            SnapshotJson = "{\"caseNumber\":\"CASE-2026-001\",\"includedFindings\":1,\"schemaVersion\":\"forensiq.report.v1\"}",
            SchemaVersion = "forensiq.report.v1",
            GeneratedByUserId = investigator.Id,
            GeneratedAtUtc = now.AddHours(-1),
        };

        db.ReportVersions.Add(reportVersion);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        db.ReportFindings.Add(new ReportFinding
        {
            ReportVersionId = reportVersion.Id,
            ForensicFindingId = confirmedFinding.Id,
            IsIncluded = true,
            CreatedAtUtc = now.AddHours(-1),
        });

        db.Notifications.AddRange(
            new Notification
            {
                UserId = investigator.Id,
                WorkspaceId = team.Id,
                Type = NotificationType.AnalysisCompleted,
                Title = "Analysis completed",
                Body = "Volatility analysis for finance-ws01.raw completed with 1 pending finding.",
                TargetType = "Case",
                TargetId = caseA.Id.ToString(CultureInfo.InvariantCulture),
                IsRead = false,
                CreatedAtUtc = now.AddHours(-2).AddMinutes(-40),
            },
            new Notification
            {
                UserId = supervisor.Id,
                WorkspaceId = team.Id,
                Type = NotificationType.ReportReviewRequested,
                Title = "Report ready for review",
                Body = "The technical report for CASE-2026-001 was generated.",
                TargetType = "Report",
                TargetId = report.Id.ToString(CultureInfo.InvariantCulture),
                IsRead = false,
                CreatedAtUtc = now.AddHours(-1),
            },
            new Notification
            {
                UserId = supervisor.Id,
                WorkspaceId = team.Id,
                Type = NotificationType.AnalysisCompletedWithWarnings,
                Title = "Analysis completed with warnings",
                Body = "dc01.raw completed with warnings: hashdump failed and lsadump timed out.",
                TargetType = "AnalysisRun",
                TargetId = runC.Id.ToString(CultureInfo.InvariantCulture),
                IsRead = true,
                CreatedAtUtc = now.AddHours(-11),
                ReadAtUtc = now.AddHours(-10),
            },
            new Notification
            {
                UserId = analyst.Id,
                WorkspaceId = team.Id,
                Type = NotificationType.WorkspaceEvent,
                Title = "Case archived",
                Body = "CASE-2026-005 was archived after review.",
                TargetType = "Case",
                TargetId = caseE.Id.ToString(CultureInfo.InvariantCulture),
                IsRead = true,
                CreatedAtUtc = now.AddDays(-20),
                ReadAtUtc = now.AddDays(-19),
            },
            new Notification
            {
                UserId = investigator.Id,
                WorkspaceId = team.Id,
                Type = NotificationType.AnalysisFailed,
                Title = "Analysis failed",
                Body = "failed-analysis.raw could not be processed. A new upload is required because the raw dump was deleted.",
                TargetType = "AnalysisRun",
                TargetId = runF1.Id.ToString(CultureInfo.InvariantCulture),
                IsRead = false,
                CreatedAtUtc = now.AddHours(-1),
            });

        db.AuditLogs.AddRange(
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.WorkspaceCreated, "Workspace", team.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-27), "seed"),
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.WorkspaceMemberAdded, "WorkspaceMember", investigator.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-26), "seed"),
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.CaseCreated, "Case", caseA.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-3), "seed"),
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.CaseCreated, "Case", caseB.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-2), "seed"),
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.CaseCreated, "Case", caseC.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-5), "seed"),
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.CaseClosed, "Case", caseD.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-7), "seed"),
            CreateAuditLog(team.Id, investigator.Id, AuditAction.EvidenceUploaded, "Evidence", evidenceA.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-3).AddHours(3), "seed"),
            CreateAuditLog(team.Id, investigator.Id, AuditAction.AnalysisStarted, "AnalysisRun", runA.Id.ToString(CultureInfo.InvariantCulture), now.AddDays(-3).AddHours(4), "seed"),
            CreateAuditLog(team.Id, null, AuditAction.AnalysisCompleted, "AnalysisRun", runA.Id.ToString(CultureInfo.InvariantCulture), now.AddHours(-2).AddMinutes(-40), "system"),
            CreateAuditLog(team.Id, null, AuditAction.AnalysisFailed, "AnalysisRun", runF1.Id.ToString(CultureInfo.InvariantCulture), now.AddHours(-1), "system"),
            CreateAuditLog(team.Id, supervisor.Id, AuditAction.FindingVerified, "ForensicFinding", confirmedFinding.Id.ToString(CultureInfo.InvariantCulture), now.AddHours(-2), "seed"),
            CreateAuditLog(team.Id, investigator.Id, AuditAction.ReportGenerated, "Report", report.Id.ToString(CultureInfo.InvariantCulture), now.AddHours(-1), "seed"));

        db.EvidenceCustodyLogs.AddRange(
            CreateCustodyLog(evidenceA.Id, CustodyAction.Created, investigator.Id, syntheticHash, "Evidence record created.", now.AddDays(-3).AddHours(3)),
            CreateCustodyLog(evidenceA.Id, CustodyAction.UploadCompleted, investigator.Id, syntheticHash, "Chunked upload completed (synthetic demo).", now.AddDays(-3).AddHours(3)),
            CreateCustodyLog(evidenceA.Id, CustodyAction.HashVerified, investigator.Id, syntheticHash, "SHA-256 recorded at upload time.", now.AddDays(-3).AddHours(3)),
            CreateCustodyLog(evidenceA.Id, CustodyAction.AnalysisStarted, investigator.Id, syntheticHash, "Volatility attempt 1 started.", now.AddDays(-3).AddHours(4)),
            CreateCustodyLog(evidenceA.Id, CustodyAction.AnalysisCompleted, investigator.Id, syntheticHash, "Analysis run completed.", now.AddHours(-2).AddMinutes(-40)),
            CreateCustodyLog(evidenceA.Id, CustodyAction.RawDumpDeleted, null, syntheticHash, "Synthetic raw dump represented as deleted; no bytes were stored by the seeder.", now.AddHours(-2).AddMinutes(-30)),
            CreateCustodyLog(evidenceC.Id, CustodyAction.Created, investigator.Id, HashToken("seed-dc01"), "Evidence record created.", now.AddDays(-5).AddHours(5)),
            CreateCustodyLog(evidenceC.Id, CustodyAction.AnalysisCompleted, investigator.Id, HashToken("seed-dc01"), "Analysis completed with plugin warnings.", now.AddHours(-11)),
            CreateCustodyLog(evidenceC.Id, CustodyAction.RawDumpDeleted, null, HashToken("seed-dc01"), "Raw dump deleted after processing.", rawDeletedAtUtc),
            CreateCustodyLog(evidenceF5.Id, CustodyAction.AnalysisStarted, investigator.Id, HashToken("seed-failed"), "Volatility attempt 1 started.", now.AddHours(-3)),
            CreateCustodyLog(evidenceF5.Id, CustodyAction.AnalysisCompleted, investigator.Id, HashToken("seed-failed"), "Analysis failed during Volatility execution.", now.AddHours(-1)),
            CreateCustodyLog(evidenceF5.Id, CustodyAction.RawDumpDeleted, null, HashToken("seed-failed"), "Raw dump deleted after the failed attempt.", now.AddHours(-1)));

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await output.WriteLineAsync("ForensIQ demo data seeded:").ConfigureAwait(false);
        await output.WriteLineAsync($"  Team workspace : {DemoWorkspaceName}").ConfigureAwait(false);
        await output.WriteLineAsync("  Cases          : CASE-2026-001..006 (all statuses and priorities)").ConfigureAwait(false);
        await output.WriteLineAsync($"  Accounts       : {SupervisorEmail} / {InvestigatorEmail} / {AnalystEmail}").ConfigureAwait(false);
        await output.WriteLineAsync($"  Demo password  : {DemoPassword}").ConfigureAwait(false);
        await output.WriteLineAsync($"  Storage root   : {storage.RootPath}").ConfigureAwait(false);
        return 0;
    }

    private static User CreateUser(string name, string email, PasswordHasher<User> hasher, DateTime createdAtUtc, DateTime lastLoginAtUtc)
    {
        var user = new User
        {
            Name = name,
            Email = email,
            IsEmailVerified = true,
            EmailVerifiedAtUtc = createdAtUtc,
            IsActive = true,
            LastLoginAtUtc = lastLoginAtUtc,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = createdAtUtc,
        };

        user.PasswordHash = hasher.HashPassword(user, DemoPassword);
        return user;
    }

    private static Workspace CreateWorkspace(string name, WorkspaceType type, int ownerId, DateTime createdAtUtc) => new()
    {
        Name = name,
        WorkspaceType = type,
        OwnerId = ownerId,
        CreatedAtUtc = createdAtUtc,
        UpdatedAtUtc = createdAtUtc,
    };

    private static WorkspaceMember CreateMember(int workspaceId, int userId, WorkspaceRole role, int? invitedByUserId, DateTime joinedAtUtc) => new()
    {
        WorkspaceId = workspaceId,
        UserId = userId,
        Role = role,
        InvitedByUserId = invitedByUserId,
        JoinedAtUtc = joinedAtUtc,
        IsActive = true,
    };

    private static Case CreateCase(
        int workspaceId,
        string caseNumber,
        string title,
        string description,
        string referenceNumber,
        string tags,
        CaseStatus status,
        CasePriority priority,
        int createdByUserId,
        DateTime createdAtUtc,
        DateTime updatedAtUtc) => new()
        {
            WorkspaceId = workspaceId,
            CaseNumber = caseNumber,
            Title = title,
            Description = description,
            ReferenceNumber = referenceNumber,
            Tags = tags,
            CaseStatus = status,
            Priority = priority,
            CreatedByUserId = createdByUserId,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
            ClosedAtUtc = status == CaseStatus.Closed ? updatedAtUtc : null,
        };

    private static CaseAssignment CreateAssignment(
        int caseId, int investigatorId, int assignedByUserId, DateTime assignedAtUtc, string notes) => new()
        {
            CaseId = caseId,
            InvestigatorId = investigatorId,
            AssignedByUserId = assignedByUserId,
            AssignedAtUtc = assignedAtUtc,
            Notes = notes,
        };

    private static Investigation CreateInvestigation(int caseId, int createdByUserId, DateTime startedAtUtc, DateTime updatedAtUtc) => new()
    {
        CaseId = caseId,
        Title = "Investigation 1",
        Summary = "Synthetic demo investigation.",
        InvestigationStatus = InvestigationStatus.Active,
        CreatedByUserId = createdByUserId,
        StartedAtUtc = startedAtUtc,
        CreatedAtUtc = startedAtUtc,
        UpdatedAtUtc = updatedAtUtc,
    };

    private static Evidence CreateEvidence(
        int caseId,
        int uploadedByUserId,
        string originalFileName,
        string storageName,
        string storagePath,
        EvidenceStatus status,
        long sizeBytes,
        string integrityHash,
        string description,
        DateTime uploadedAtUtc,
        DateTime? rawDumpDeletedAtUtc,
        DeletionOutcome deletionOutcome,
        string? deletionMethod,
        string? deletionVerification) => new()
        {
            CaseId = caseId,
            UploadedByUserId = uploadedByUserId,
            FileName = originalFileName,
            StorageName = storageName,
            StoragePath = storagePath,
            ContentType = "application/octet-stream",
            Description = description,
            EvidenceType = EvidenceType.MemoryDump,
            EvidenceStatus = status,
            SizeBytes = sizeBytes,
            IntegrityHash = integrityHash,
            HashAlgorithm = "SHA-256",
            UploadedAtUtc = uploadedAtUtc,
            VerifiedAtUtc = status == EvidenceStatus.Verified ? uploadedAtUtc : null,
            RawDumpDeletedAtUtc = rawDumpDeletedAtUtc,
            RawDumpDeletionOutcome = deletionOutcome,
            RawDumpDeletionMethod = deletionMethod,
            RawDumpDeletionVerification = deletionVerification,
            CreatedAtUtc = uploadedAtUtc,
            UpdatedAtUtc = uploadedAtUtc,
        };

    private static UploadSession CreateUploadSession(
        int evidenceId,
        int createdByUserId,
        UploadSessionStatus status,
        int totalChunks,
        long totalBytes,
        long receivedBytes,
        string receivedChunksJson,
        DateTime createdAtUtc,
        DateTime lastActivityAtUtc) => new()
        {
            EvidenceId = evidenceId,
            CreatedByUserId = createdByUserId,
            UploadSessionStatus = status,
            ChunkSizeBytes = 16 * 1024 * 1024,
            TotalChunks = totalChunks,
            TotalBytes = totalBytes,
            ReceivedBytes = receivedBytes,
            ReceivedChunksJson = receivedChunksJson,
            ExpiresAtUtc = createdAtUtc.AddDays(1),
            CreatedAtUtc = createdAtUtc,
            LastActivityAtUtc = lastActivityAtUtc,
            CompletedAtUtc = status == UploadSessionStatus.Completed ? lastActivityAtUtc : null,
            FailureReason = status == UploadSessionStatus.Rejected ? "File failed the memory-image sanity check." : null,
        };

    private static AnalysisRun CreateRun(
        int evidenceId,
        int initiatedByUserId,
        AnalysisRunStatus status,
        int attemptNumber,
        AnalysisStage? currentStage,
        DateTime createdAtUtc,
        DateTime? completedAtUtc,
        int? deterministicScore,
        int? aiBlendedScore,
        DateTime? rawDumpDeletionAttemptedAtUtc,
        DeletionOutcome deletionOutcome,
        string? deletionMethod,
        string? deletionVerification,
        string? failureReason) => new()
        {
            EvidenceId = evidenceId,
            InitiatedByUserId = initiatedByUserId,
            AnalysisRunStatus = status,
            AttemptNumber = attemptNumber,
            VolatilityToolName = "Volatility",
            VolatilityToolVersion = "2.26.0-mock",
            NormalizedSchemaVersion = "forensiq.normalized.v1",
            CorrelationId = "seed-correlation-" + attemptNumber.ToString(CultureInfo.InvariantCulture),
            DeterministicScore = deterministicScore,
            AiBlendedScore = aiBlendedScore,
            CurrentStage = currentStage,
            CreatedAtUtc = createdAtUtc,
            StartedAtUtc = status == AnalysisRunStatus.Queued ? null : createdAtUtc,
            CompletedAtUtc = completedAtUtc,
            FailureReason = failureReason,
            RawDumpDeletionAttemptedAtUtc = rawDumpDeletionAttemptedAtUtc,
            RawDumpDeletionOutcome = deletionOutcome,
            RawDumpDeletionMethod = deletionMethod,
            RawDumpDeletionVerification = deletionVerification,
            UpdatedAtUtc = completedAtUtc ?? createdAtUtc,
        };

    private static void AddCompletedStages(AppDbContext db, int runId, DateTime startedAtUtc, DateTime completedAtUtc)
    {
        var stageOrder = Enum.GetValues<AnalysisStage>();
        var step = (completedAtUtc - startedAtUtc).Ticks / stageOrder.Length;

        for (var index = 0; index < stageOrder.Length; index++)
        {
            var stageStart = startedAtUtc.AddTicks(step * index);
            var stageEnd = index == stageOrder.Length - 1 ? completedAtUtc : startedAtUtc.AddTicks(step * (index + 1));
            db.AnalysisStageEvents.Add(
                CreateStageEvent(runId, stageOrder[index], AnalysisStageStatus.Completed, stageStart, stageEnd, null));
        }
    }

    private static void AddPendingStages(AppDbContext db, int runId, DateTime createdAtUtc)
    {
        foreach (var stage in Enum.GetValues<AnalysisStage>())
        {
            db.AnalysisStageEvents.Add(
                CreateStageEvent(runId, stage, AnalysisStageStatus.Pending, null, null, null));
        }
    }

    private static AnalysisStageEvent CreateStageEvent(
        int runId,
        AnalysisStage stage,
        AnalysisStageStatus status,
        DateTime? startedAtUtc,
        DateTime? completedAtUtc,
        string? errorMessage) => new()
        {
            AnalysisRunId = runId,
            Stage = stage,
            StageStatus = status,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            ErrorMessage = errorMessage,
            CreatedAtUtc = startedAtUtc ?? DateTime.UtcNow,
        };

    private static void AddPluginRun(
        AppDbContext db,
        int analysisRunId,
        string pluginName,
        PluginRunStatus status,
        int? rowCount,
        long? durationMs,
        DateTime now)
    {
        db.PluginRuns.Add(new PluginRun
        {
            AnalysisRunId = analysisRunId,
            PluginName = pluginName,
            PluginVersion = "2.26.0-mock",
            PluginRunStatus = status,
            ExitCode = status == PluginRunStatus.Completed ? 0 : status == PluginRunStatus.Pending ? null : 1,
            DurationMs = durationMs,
            RowCount = rowCount,
            ParametersJson = "{}",
            ErrorMessage = status switch
            {
                PluginRunStatus.Failed => "Synthetic plugin failure recorded by the demo seed.",
                PluginRunStatus.TimedOut => "Synthetic plugin timeout recorded by the demo seed.",
                _ => null,
            },
            CreatedAtUtc = now.AddDays(-3).AddHours(4),
            StartedAtUtc = status == PluginRunStatus.Pending ? null : now.AddDays(-3).AddHours(4),
            CompletedAtUtc = status is PluginRunStatus.Completed or PluginRunStatus.Failed or PluginRunStatus.TimedOut
                ? now.AddDays(-3).AddHours(4).AddSeconds(1)
                : null,
        });
    }

    private static ForensicFinding CreateFinding(
        int investigationId,
        int analysisRunId,
        string title,
        string description,
        string category,
        FindingSeverity severity,
        int riskScore,
        int? aiConfidence,
        int? aiScore,
        VerificationStatus verificationStatus,
        string? techniqueId,
        string? tactic,
        string deduplicationKey,
        int? verifiedByUserId,
        DateTime? verifiedAtUtc,
        string? verificationNote,
        DateTime createdAtUtc) => new()
        {
            InvestigationId = investigationId,
            AnalysisRunId = analysisRunId,
            Title = title,
            Description = description,
            Category = category,
            Severity = severity,
            RiskScore = riskScore,
            AiConfidence = aiConfidence,
            AiScore = aiScore,
            VerificationStatus = verificationStatus,
            AttackTechniqueId = techniqueId,
            AttackTactic = tactic,
            ScoreBreakdownJson = "{\"severity\":30,\"anomaly\":22,\"aiConfidence\":18,\"iocReputation\":12}",
            ProvenanceJson = "{\"provider\":\"mock\",\"model\":\"mock-ai-1\",\"contractVersion\":\"forensiq.ai.v1\"}",
            DeduplicationKey = deduplicationKey,
            CreatedByUserId = null,
            VerifiedByUserId = verifiedByUserId,
            VerifiedAtUtc = verifiedAtUtc,
            VerificationNote = verificationNote,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = verifiedAtUtc ?? createdAtUtc,
        };

    private static FindingEvidence CreateFindingEvidence(
        int findingId, int evidenceId, string artifactReference, DateTime createdAtUtc) => new()
        {
            ForensicFindingId = findingId,
            EvidenceId = evidenceId,
            ArtifactReference = artifactReference,
            CreatedAtUtc = createdAtUtc,
        };

    private static TimelineEvent CreateTimelineEvent(
        int timelineId,
        int? findingId,
        TimelineEventType eventType,
        DateTime occurredAtUtc,
        string title,
        string description,
        bool isSuspicious,
        string techniqueId,
        string evidenceReference,
        int sortOrder,
        DateTime now) => new()
        {
            TimelineId = timelineId,
            ForensicFindingId = findingId,
            TimelineEventType = eventType,
            OccurredAtUtc = occurredAtUtc,
            Title = title,
            Description = description,
            IsSuspicious = isSuspicious,
            AttackTechniqueId = techniqueId,
            EvidenceReference = evidenceReference,
            SortOrder = sortOrder,
            CreatedAtUtc = now.AddHours(-2).AddMinutes(-30),
        };

    private static JobRecord CreateJob(
        int workspaceId,
        JobType jobType,
        JobStatus status,
        int priority,
        string deduplicationKey,
        string payloadJson,
        int attemptCount,
        DateTime scheduledAtUtc,
        DateTime? startedAtUtc,
        DateTime? completedAtUtc,
        string? lastError) => new()
        {
            WorkspaceId = workspaceId,
            JobType = jobType,
            JobStatus = status,
            Priority = priority,
            DeduplicationKey = deduplicationKey,
            PayloadJson = payloadJson,
            AttemptCount = attemptCount,
            MaxAttempts = 3,
            ScheduledAtUtc = scheduledAtUtc,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            LastError = lastError,
            CreatedAtUtc = scheduledAtUtc,
            UpdatedAtUtc = completedAtUtc ?? scheduledAtUtc,
        };

    private static AuditLog CreateAuditLog(
        int workspaceId,
        int? userId,
        AuditAction action,
        string entityType,
        string entityId,
        DateTime createdAtUtc,
        string actor) => new()
        {
            WorkspaceId = workspaceId,
            UserId = userId,
            AuditAction = action,
            EntityType = entityType,
            EntityId = entityId,
            CorrelationId = "seed-correlation-001",
            DetailsJson = $"{{\"actor\":\"{actor}\",\"source\":\"demo-seed\"}}",
            CreatedAtUtc = createdAtUtc,
        };

    private static EvidenceCustodyLog CreateCustodyLog(
        int evidenceId,
        CustodyAction action,
        int? performedByUserId,
        string evidenceHash,
        string details,
        DateTime createdAtUtc) => new()
        {
            EvidenceId = evidenceId,
            CustodyAction = action,
            PerformedByUserId = performedByUserId,
            EvidenceHash = evidenceHash,
            Details = details,
            CreatedAtUtc = createdAtUtc,
        };

    private static string HashToken(string value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant();

    private static string HashBytes(byte[] value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(value)).ToLowerInvariant();
}
