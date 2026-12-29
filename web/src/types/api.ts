/** Wire types mirrored from the ASP.NET Core DTOs. Enums are numeric (no string converter). */

export type WorkspaceType = 0 | 1
export type WorkspaceRole = 0 | 1
export type CaseStatus = 0 | 1 | 2 | 3 | 4
export type CasePriority = 0 | 1 | 2 | 3
export type AuditAction = number
export type EvidenceType = 0 | 1
export type AnalysisRunStatus = 0 | 1 | 2 | 3 | 4 | 5
export type AnalysisStage = 0 | 1 | 2 | 3 | 4
export type AnalysisStageStatus = 0 | 1 | 2 | 3 | 4
export type PluginRunStatus = 0 | 1 | 2 | 3 | 4 | 5
export type NormalizedArtifactType = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8
export type FindingSeverity = 0 | 1 | 2 | 3
export type VerificationStatus = 0 | 1 | 2
export type EvidenceStatus = 0 | 1 | 2 | 3 | 4 | 5 | 6
export type UploadSessionStatus = 0 | 1 | 2 | 3 | 4 | 5 | 6
export type CustodyAction = number
export type DeletionOutcome = 0 | 1 | 2 | 3

export interface AuthenticatedUser {
  id: number
  name: string
  email: string
  isEmailVerified: boolean
}

export interface AccessTokenResponse {
  accessToken: string
  expiresAtUtc: string
  tokenType: string
  csrfToken: string
  user: AuthenticatedUser
}

export interface RegisterResponse {
  message: string
  verificationToken: string | null
}

export interface ForgotPasswordResponse {
  message: string
  resetToken: string | null
}

export interface MessageResponse {
  message: string
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasNextPage: boolean
}

export interface WorkspaceSummary {
  id: number
  name: string
  workspaceType: WorkspaceType
  role: WorkspaceRole
  isOwner: boolean
  createdAtUtc: string
}

export interface WorkspaceMember {
  userId: number
  name: string
  email: string
  role: WorkspaceRole
  isActive: boolean
  joinedAtUtc: string
}

export interface CaseAssignee {
  userId: number
  name: string
  assignedAtUtc: string
}

export interface CaseSummary {
  id: number
  caseNumber: string
  title: string
  description: string | null
  workspaceId: number
  workspaceName: string
  status: CaseStatus
  priority: CasePriority
  referenceNumber: string | null
  tags: string[]
  createdByUserId: number
  createdByName: string
  assignedInvestigators: CaseAssignee[]
  createdAtUtc: string
  updatedAtUtc: string
  closedAtUtc: string | null
  rowVersion: string
}

export interface CasePermissions {
  canEdit: boolean
  canChangeStatus: boolean
  canAssign: boolean
  canDelete: boolean
}

export interface CaseDetail {
  case: CaseSummary
  availableTransitions: string[]
  permissions: CasePermissions
}

export interface CaseHistoryItem {
  id: number
  action: string
  actorUserId: number | null
  actorName: string | null
  detailsJson: string | null
  createdAtUtc: string
}

export interface DashboardCount {
  key: string
  count: number
}

export interface DashboardActivityItem {
  id: number
  action: string
  actorUserId: number | null
  actorName: string | null
  entityType: string | null
  entityId: string | null
  createdAtUtc: string
}

export interface DashboardActivityDay {
  dateUtc: string
  count: number
}

export interface DashboardSummary {
  workspaceCount: number
  totalCases: number
  activeCases: number
  casesByStatus: DashboardCount[]
  casesByPriority: DashboardCount[]
  recentCases: CaseSummary[]
  recentActivity: DashboardActivityItem[]
  activityByDay: DashboardActivityDay[]
  unavailableMetrics: string[]
}

export interface EvidenceSummary {
  id: number
  caseId: number
  fileName: string
  description: string | null
  evidenceType: EvidenceType
  evidenceStatus: EvidenceStatus
  sizeBytes: number
  integrityHash: string | null
  hashAlgorithm: string
  uploadedAtUtc: string
  verifiedAtUtc: string | null
  rawDumpDeletionOutcome: DeletionOutcome
  rawDumpDeletedAtUtc: string | null
  rawDumpDeletionMethod: string | null
  rawDumpDeletionVerification: string | null
  rawDumpAvailable: boolean
  uploadedByUserId: number
  uploadedByName: string
  createdAtUtc: string
  updatedAtUtc: string
}

export interface UploadSession {
  id: number
  evidenceId: number
  status: UploadSessionStatus
  chunkSizeBytes: number
  totalChunks: number
  totalBytes: number
  receivedBytes: number
  receivedChunks: number[]
  expiresAtUtc: string
  createdAtUtc: string
  lastActivityAtUtc: string
  completedAtUtc: string | null
  failureReason: string | null
}

export interface UploadStart {
  evidence: EvidenceSummary
  session: UploadSession
}

export interface UploadComplete extends UploadStart {}

export interface EvidenceCustodyEntry {
  id: number
  custodyAction: CustodyAction
  performedByUserId: number | null
  performedByName: string | null
  evidenceHash: string | null
  details: string | null
  createdAtUtc: string
}

export interface EvidenceDetail {
  evidence: EvidenceSummary
  uploadSession: UploadSession | null
  recentCustody: EvidenceCustodyEntry[]
}

export interface RawDumpDeletionResult {
  evidenceId: number
  analysisRunId: number | null
  outcome: DeletionOutcome
  method: string
  verification: string | null
  deletedAtUtc: string | null
  changed: boolean
}

export interface StartUploadInput {
  fileName: string
  description: string | null
  sizeBytes: number
  chunkSizeBytes: number
  totalChunks: number
  evidenceType: EvidenceType
}

export interface CreateCaseInput {
  workspaceId: number
  title: string
  description: string | null
  referenceNumber: string | null
  priority: CasePriority
  tags: string[]
  assigneeIds: number[]
}

export interface UpdateCaseInput {
  title: string
  description: string | null
  referenceNumber: string | null
  priority: CasePriority
  tags: string[]
  rowVersion: string
}

export interface AnalysisStartResponse {
  analysisRunId: number
  jobId: number
  attemptNumber: number
  status: AnalysisRunStatus
  currentStage: AnalysisStage | null
  createdAtUtc: string
  message: string
}

export interface AnalysisRunSummary {
  analysisRunId: number
  evidenceId: number
  caseId: number
  attemptNumber: number
  status: AnalysisRunStatus
  currentStage: AnalysisStage | null
  createdAtUtc: string
  completedAtUtc: string | null
  deterministicScore: number | null
  aiBlendedScore: number | null
}

export interface AnalysisStageInfo {
  stage: AnalysisStage
  status: AnalysisStageStatus
  startedAtUtc: string | null
  completedAtUtc: string | null
  errorMessage: string | null
}

export interface PluginRunInfo {
  pluginRunId: number
  pluginName: string
  pluginVersion: string
  status: PluginRunStatus
  exitCode: number | null
  durationMs: number | null
  rowCount: number | null
  errorMessage: string | null
}

export interface AnalysisStatus {
  analysisRunId: number
  evidenceId: number
  caseId: number
  attemptNumber: number
  status: AnalysisRunStatus
  currentStage: AnalysisStage | null
  createdAtUtc: string
  startedAtUtc: string | null
  completedAtUtc: string | null
  failureReason: string | null
  deterministicScore: number | null
  aiBlendedScore: number | null
  progressPercent: number
  stages: AnalysisStageInfo[]
  plugins: PluginRunInfo[]
  rawDumpDeletion: RawDumpDeletionResult
  volatilityToolName: string
  volatilityToolVersion: string
}

export interface NormalizedArtifact {
  artifactId: number
  stableId: string
  artifactType: NormalizedArtifactType
  name: string
  occurredAtUtc: string | null
  isSuspicious: boolean
  indicators: string[]
  dataJson: string
}

export interface AdvisoryFinding {
  findingId: number
  title: string
  description: string
  category: string
  severity: FindingSeverity
  riskScore: number
  aiConfidence: number | null
  aiScore: number | null
  verificationStatus: VerificationStatus
  attackTechniqueId: string | null
  attackTactic: string | null
  evidenceReferences: string[]
}

export interface AnalysisScore {
  version: string
  deterministicScore: number
  aiConfidence: number | null
  blendedScore: number
  breakdownJson: string
}

export interface AnalysisResults {
  analysisRunId: number
  status: AnalysisRunStatus
  aiSummary: string | null
  artifacts: NormalizedArtifact[]
  findings: AdvisoryFinding[]
  score: AnalysisScore | null
}

export interface UserProfile {
  id: number
  name: string
  email: string
  isEmailVerified: boolean
  createdAtUtc: string
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  errors?: Record<string, string[]>
  [key: string]: unknown
}

/** A single human-readable value for a `ProblemDetails.errors` bag. */
export function firstFieldError(problem: ProblemDetails | undefined): string | undefined {
  if (!problem?.errors) {
    return undefined
  }

  for (const messages of Object.values(problem.errors)) {
    if (messages.length > 0) {
      return messages[0]
    }
  }

  return undefined
}

export interface NotificationItem {
  id: number
  type: number
  title: string
  body: string
  targetType: string | null
  targetId: string | null
  isRead: boolean
  createdAtUtc: string
  readAtUtc: string | null
}

export interface UnreadCount {
  count: number
}

export interface TimelineEventItem {
  id: number
  type: number
  occurredAtUtc: string
  title: string
  description: string
  isSuspicious: boolean
  attackTechniqueId: string | null
  evidenceReference: string | null
  forensicFindingId: number | null
}

export interface CaseTimeline {
  timelineId: number | null
  version: string | null
  generatedAtUtc: string | null
  events: TimelineEventItem[]
}

// ---- Findings review ----

export interface CaseFinding {
  findingId: number
  caseId: number
  investigationId: number
  analysisRunId: number | null
  evidenceId: number | null
  title: string
  description: string
  category: string
  severity: FindingSeverity
  riskScore: number
  aiConfidence: number | null
  aiScore: number | null
  verificationStatus: VerificationStatus
  attackTechniqueId: string | null
  attackTactic: string | null
  evidenceReferences: string[]
  verifiedByName: string | null
  verifiedAtUtc: string | null
  verificationNote: string | null
  createdAtUtc: string
  updatedAtUtc: string
}

export interface ReviewFindingInput {
  verificationStatus: VerificationStatus
  note?: string | null
}

// ---- Global search ----

export interface CaseSearchItem {
  id: number
  caseNumber: string
  title: string
  status: CaseStatus
  priority: CasePriority
  updatedAtUtc: string
}

export interface EvidenceSearchItem {
  id: number
  caseId: number
  fileName: string
  evidenceStatus: EvidenceStatus
  sizeBytes: number
  uploadedAtUtc: string
}

export interface FindingSearchItem {
  id: number
  caseId: number
  analysisRunId: number | null
  title: string
  severity: FindingSeverity
  verificationStatus: VerificationStatus
}

export interface RunSearchItem {
  id: number
  caseId: number
  evidenceId: number
  evidenceFileName: string
  status: AnalysisRunStatus
  createdAtUtc: string
  completedAtUtc: string | null
}

export interface NotificationSearchItem {
  id: number
  type: number
  title: string
  isRead: boolean
  createdAtUtc: string
}

export interface SearchResults {
  query: string
  cases: CaseSearchItem[]
  evidence: EvidenceSearchItem[]
  findings: FindingSearchItem[]
  runs: RunSearchItem[]
  notifications: NotificationSearchItem[]
}

// ---- AI assistant ----

export interface AssistantConversationItem {
  conversationId: number
  title: string
  provider: string
  model: string
  messageCount: number
  createdAtUtc: string
  updatedAtUtc: string
}

export interface AssistantMessageItem {
  messageId: number
  sequenceNumber: number
  role: string
  content: string
  evidenceReferences: string[]
  createdAtUtc: string
}

export interface AssistantConversationDetail {
  conversationId: number
  title: string
  provider: string
  model: string
  createdAtUtc: string
  messages: AssistantMessageItem[]
}

export interface SendAssistantMessageResponse {
  conversationId: number
  provider: string
  model: string
  userMessage: AssistantMessageItem
  assistantMessage: AssistantMessageItem
}

// ---- Reports ----

export interface ReportListItem {
  reportId: number
  investigationId: number
  title: string
  reportType: number
  status: number
  latestVersionNumber: number
  generatedAtUtc: string
  generatedByName: string
}

export interface ReportVersionItem {
  versionId: number
  versionNumber: number
  status: number
  sha256: string
  sizeBytes: number
  generatedAtUtc: string
  generatedByName: string
}

export interface ReportEvidenceItem {
  id: number
  fileName: string
  evidenceType: EvidenceType
  evidenceStatus: EvidenceStatus
  sizeBytes: number
  integrityHash: string | null
  uploadedByName: string | null
  uploadedAtUtc: string
}

export interface ReportRunItem {
  id: number
  evidenceId: number
  evidenceFileName: string
  status: AnalysisRunStatus
  attemptNumber: number
  deterministicScore: number | null
  aiBlendedScore: number | null
  volatilityToolName: string
  createdAtUtc: string
  completedAtUtc: string | null
}

export interface ReportFindingItem {
  id: number
  analysisRunId: number | null
  title: string
  description: string
  category: string
  severity: FindingSeverity
  riskScore: number
  verificationStatus: VerificationStatus
  attackTechniqueId: string | null
  attackTactic: string | null
  verifiedByName: string | null
  verifiedAtUtc: string | null
  verificationNote: string | null
  evidenceReferences: string[]
}

export interface ReportEventItem {
  id: number
  occurredAtUtc: string
  title: string
  description: string
  isSuspicious: boolean
  attackTechniqueId: string | null
}

export interface ReportArtifactItem {
  stableId: string
  artifactType: NormalizedArtifactType
  name: string
  isSuspicious: boolean
  indicators: string[]
  occurredAtUtc: string | null
}

export interface ReportNoteItem {
  id: number
  authorName: string
  content: string
  createdAtUtc: string
}

export interface ReportSnapshot {
  schemaVersion: string
  caseNumber: string
  caseTitle: string
  caseDescription: string | null
  caseStatus: CaseStatus
  generatedAtUtc: string
  generatedByName: string
  evidence: ReportEvidenceItem[]
  runs: ReportRunItem[]
  findings: ReportFindingItem[]
  timelineEvents: ReportEventItem[]
  suspiciousArtifacts: ReportArtifactItem[]
  notes: ReportNoteItem[]
}

export interface ReportDetail {
  reportId: number
  investigationId: number
  title: string
  reportType: number
  status: number
  latestVersionNumber: number
  generatedAtUtc: string
  generatedByName: string
  versions: ReportVersionItem[]
  snapshot: ReportSnapshot
}
