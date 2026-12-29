import type {
  AnalysisRunStatus,
  AnalysisStage,
  AnalysisStageStatus,
  CasePriority,
  CaseStatus,
  CustodyAction,
  DeletionOutcome,
  EvidenceStatus,
  EvidenceType,
  FindingSeverity,
  NormalizedArtifactType,
  PluginRunStatus,
  UploadSessionStatus,
  VerificationStatus,
  WorkspaceRole,
  WorkspaceType,
} from '../types/api'

export type BadgeTone =
  | 'neutral'
  | 'accent'
  | 'success'
  | 'critical'
  | 'high'
  | 'medium'
  | 'low'
  | 'outline'

export const caseStatusLabels: Record<CaseStatus, string> = {
  0: 'Open',
  1: 'In Progress',
  2: 'Under Review',
  3: 'Completed',
  4: 'Archived',
}

/** The API enum name uses "Closed"; the UI labels it "Completed" (docs/UI_DESIGN_SPEC.md 4.6). */
export const caseStatusEnumNames: Record<CaseStatus, string> = {
  0: 'Open',
  1: 'InProgress',
  2: 'UnderReview',
  3: 'Closed',
  4: 'Archived',
}

export const caseStatusTones: Record<CaseStatus, BadgeTone> = {
  0: 'accent',
  1: 'medium',
  2: 'high',
  3: 'success',
  4: 'neutral',
}

export const casePriorityLabels: Record<CasePriority, string> = {
  0: 'Low',
  1: 'Medium',
  2: 'High',
  3: 'Critical',
}

export const casePriorityEnumNames: Record<CasePriority, string> = {
  0: 'Low',
  1: 'Medium',
  2: 'High',
  3: 'Critical',
}

export const casePriorityTones: Record<CasePriority, BadgeTone> = {
  0: 'low',
  1: 'medium',
  2: 'high',
  3: 'critical',
}

export const workspaceRoleLabels: Record<WorkspaceRole, string> = {
  0: 'Supervisor',
  1: 'Investigator',
}

export const workspaceTypeLabels: Record<WorkspaceType, string> = {
  0: 'Personal',
  1: 'Team',
}

const auditActionLabels: Record<string, string> = {
  UserRegistered: 'Account registered',
  UserLoggedIn: 'Signed in',
  UserLoggedOut: 'Signed out',
  TokenRefreshed: 'Session refreshed',
  UserEmailVerified: 'Email verified',
  UserPasswordReset: 'Password reset',
  WorkspaceCreated: 'Workspace created',
  WorkspaceMemberAdded: 'Member added',
  WorkspaceMemberRemoved: 'Member removed',
  InvitationSent: 'Invitation sent',
  InvitationAccepted: 'Invitation accepted',
  CaseCreated: 'Case created',
  CaseUpdated: 'Case updated',
  CaseAssigned: 'Investigator assigned',
  CaseClosed: 'Case completed',
  CaseDeleted: 'Case deleted',
  EvidenceUploaded: 'Evidence uploaded',
  EvidenceVerified: 'Evidence verified',
  EvidenceDownloaded: 'Evidence downloaded',
  EvidenceDeleted: 'Evidence deleted',
  AnalysisStarted: 'Analysis started',
  AnalysisCompleted: 'Analysis completed',
  AnalysisFailed: 'Analysis failed',
  FindingVerified: 'Finding reviewed',
  FindingReopened: 'Finding reopened',
  ReportGenerated: 'Report generated',
  ReportReviewed: 'Report reviewed',
  ReportExported: 'Report exported',
  AiQuestionAsked: 'AI question asked',
  AiCorrelationSubmitted: 'AI correlation submitted',
  AccessDenied: 'Access denied',
}

/** Human label for a server audit action string, with a safe camelCase fallback. */
export function auditActionLabel(action: string): string {
  const known = auditActionLabels[action]
  if (known) {
    return known
  }

  return action
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/^./, (character) => character.toUpperCase())
}

/** Dashboard chart keys are enum names ("InProgress"); render the UI label instead. */
export function dashboardStatusLabel(key: string): string {
  const index = Object.values(caseStatusEnumNames).indexOf(key)
  return index >= 0 ? caseStatusLabels[index as CaseStatus] : key
}

export function dashboardPriorityLabel(key: string): string {
  const index = Object.values(casePriorityEnumNames).indexOf(key)
  return index >= 0 ? casePriorityLabels[index as CasePriority] : key
}

/** Convert an availableTransitions enum name ("InProgress") to its numeric status. */
export function transitionStatus(name: string): CaseStatus | null {
  const index = Object.values(caseStatusEnumNames).indexOf(name)
  return index >= 0 ? (index as CaseStatus) : null
}

export const evidenceTypeLabels: Record<EvidenceType, string> = {
  0: 'Raw Memory',
  1: 'Other',
}

/** Derived evidence labels from docs/EVIDENCE_LIFECYCLE.md. No stored progress percentage exists. */
export const evidenceStatusLabels: Record<EvidenceStatus, string> = {
  0: 'Uploading',
  1: 'Uploading',
  2: 'Uploaded',
  3: 'Uploaded',
  4: 'Failed',
  5: 'Deleted',
  6: 'Failed',
}

export const evidenceStatusDetails: Record<EvidenceStatus, string> = {
  0: 'Upload not started; 0 bytes received.',
  1: 'Upload in progress; real progress comes from the upload session.',
  2: 'Bytes received and hashed; ready to start analysis.',
  3: 'Integrity verified; ready to start analysis.',
  4: 'Rejected by validation or integrity check.',
  5: 'Metadata soft-deleted; retained for audit.',
  6: 'Upload or verification failed.',
}

export const evidenceStatusTones: Record<EvidenceStatus, BadgeTone> = {
  0: 'medium',
  1: 'medium',
  2: 'success',
  3: 'success',
  4: 'critical',
  5: 'neutral',
  6: 'critical',
}

/** Upload stepper states from UI_DESIGN_SPEC.md 4.11. */
export const uploadSessionStatusLabels: Record<UploadSessionStatus, string> = {
  0: 'Waiting',
  1: 'Uploading',
  2: 'Paused',
  3: 'Uploaded',
  4: 'Failed',
  5: 'Failed',
  6: 'Failed',
}

export const deletionOutcomeLabels: Record<DeletionOutcome, string> = {
  0: 'Raw memory image retained',
  1: 'Raw memory image deleted',
  2: 'Raw memory image deletion failed; the file may still exist',
  3: 'Storage does not support verified deletion',
}

export const deletionOutcomeTones: Record<DeletionOutcome, BadgeTone> = {
  0: 'outline',
  1: 'success',
  2: 'critical',
  3: 'high',
}

const custodyActionLabels: Record<CustodyAction, string> = {
  0: 'Evidence created',
  1: 'Upload started',
  2: 'Upload completed',
  3: 'Hash verified',
  4: 'Evidence viewed',
  5: 'Evidence downloaded',
  6: 'Analysis started',
  7: 'Analysis completed',
  8: 'Raw dump deleted',
  9: 'Evidence exported',
  10: 'Evidence deleted',
}

export function custodyActionLabel(action: CustodyAction): string {
  return custodyActionLabels[action] ?? `Custody action ${action}`
}

/** Analysis run lifecycle (DomainEnums.AnalysisRunStatus). */
export const analysisRunStatusLabels: Record<AnalysisRunStatus, string> = {
  0: 'Queued',
  1: 'Running',
  2: 'Completed',
  3: 'Completed with warnings',
  4: 'Failed',
  5: 'Cancelled',
}

export const analysisRunStatusTones: Record<AnalysisRunStatus, BadgeTone> = {
  0: 'medium',
  1: 'accent',
  2: 'success',
  3: 'high',
  4: 'critical',
  5: 'neutral',
}

export const analysisStageLabels: Record<AnalysisStage, string> = {
  0: 'Evidence validation',
  1: 'Volatility analysis',
  2: 'Artifact extraction',
  3: 'Result normalization',
  4: 'Analysis completion',
}

export const analysisStageStatusLabels: Record<AnalysisStageStatus, string> = {
  0: 'Pending',
  1: 'Running',
  2: 'Completed',
  3: 'Failed',
  4: 'Skipped',
}

export const pluginRunStatusLabels: Record<PluginRunStatus, string> = {
  0: 'Pending',
  1: 'Running',
  2: 'Completed',
  3: 'Failed',
  4: 'Skipped',
  5: 'Timed out',
}

export const pluginRunStatusTones: Record<PluginRunStatus, BadgeTone> = {
  0: 'medium',
  1: 'accent',
  2: 'success',
  3: 'critical',
  4: 'neutral',
  5: 'high',
}

export const artifactTypeLabels: Record<NormalizedArtifactType, string> = {
  0: 'Processes',
  1: 'Network connections',
  2: 'Modules',
  3: 'Registry',
  4: 'Services',
  5: 'Drivers',
  6: 'Handles',
  7: 'Users',
  8: 'Other',
}

export const artifactTypeValues: NormalizedArtifactType[] = [0, 1, 2, 3, 4, 5, 6, 7, 8]

export const findingSeverityLabels: Record<FindingSeverity, string> = {
  0: 'Low',
  1: 'Medium',
  2: 'High',
  3: 'Critical',
}

export const findingSeverityTones: Record<FindingSeverity, BadgeTone> = {
  0: 'low',
  1: 'medium',
  2: 'high',
  3: 'critical',
}

export const verificationStatusLabels: Record<VerificationStatus, string> = {
  0: 'Pending review',
  1: 'Confirmed',
  2: 'False positive',
}

export const verificationStatusTones: Record<VerificationStatus, BadgeTone> = {
  0: 'medium',
  1: 'success',
  2: 'neutral',
}

/** True while a run can still change state; drives polling and enabled actions. */
export function analysisRunIsActive(status: AnalysisRunStatus): boolean {
  return status === 0 || status === 1
}

/** True when a run produced a results payload worth reviewing. */
export function analysisRunHasResults(status: AnalysisRunStatus): boolean {
  return status === 2 || status === 3
}

/**
 * True only when the backend confirms a successful deletion or reports that no bytes are present.
 * Failed and unsupported deletion outcomes are deliberately NOT treated as absence: the file may
 * still exist and the UI must not imply it was purged.
 */
export function rawDumpAbsent(outcome: DeletionOutcome, rawDumpAvailable: boolean): boolean {
  return outcome === 1 || !rawDumpAvailable
}

/** True when download/verification of the original bytes is currently possible. */
export function rawDumpUsable(outcome: DeletionOutcome, rawDumpAvailable: boolean): boolean {
  return outcome === 0 && rawDumpAvailable
}

export const notificationTypeLabels: Record<number, string> = {
  0: 'Analysis completed',
  1: 'Analysis completed with warnings',
  2: 'Analysis failed',
  3: 'Report ready for review',
  4: 'Invitation received',
  5: 'Workspace event',
  6: 'System',
}

export const notificationTypeTones: Record<number, BadgeTone> = {
  0: 'success',
  1: 'medium',
  2: 'critical',
  3: 'accent',
  4: 'accent',
  5: 'neutral',
  6: 'neutral',
}

export const timelineEventTypeLabels: Record<number, string> = {
  0: 'Logon',
  1: 'Process start',
  2: 'Command executed',
  3: 'Network connection',
  4: 'Code injection',
  5: 'File activity',
  6: 'Registry activity',
  7: 'Service activity',
  8: 'Logoff',
  9: 'Other',
}

export const timelineEventTypeTones: Record<number, BadgeTone> = {
  0: 'neutral',
  1: 'accent',
  2: 'high',
  3: 'medium',
  4: 'critical',
  5: 'medium',
  6: 'medium',
  7: 'accent',
  8: 'neutral',
  9: 'neutral',
}
