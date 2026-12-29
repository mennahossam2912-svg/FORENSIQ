import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import {
  ArrowLeft,
  Calendar,
  Clock3,
  FileText,
  Hash,
  Microscope,
  Pencil,
  ShieldAlert,
  Trash2,
  Upload,
  UserPlus,
} from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { casesApi } from '../api/cases'
import { evidenceApi } from '../api/evidence'
import { ApiError } from '../lib/http'
import { PageHeader } from '../components/layout/PageHeader'
import { Button } from '../components/ui/Button'
import { Badge } from '../components/ui/Badge'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Dialog } from '../components/ui/Dialog'
import { Field, Select, TextArea, TextInput } from '../components/ui/Form'
import { EmptyState, ErrorState, InlineNotice, Skeleton } from '../components/ui/Feedback'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import { Tabs } from '../components/ui/Tabs'
import { Stepper, type StepItem } from '../components/ui/Stepper'
import { useToast } from '../components/ui/Toast'
import {
  analysisRunHasResults,
  analysisRunStatusLabels,
  analysisRunStatusTones,
  auditActionLabel,
  casePriorityLabels,
  casePriorityTones,
  caseStatusLabels,
  caseStatusTones,
  evidenceStatusLabels,
  evidenceStatusTones,
  evidenceTypeLabels,
  findingSeverityLabels,
  findingSeverityTones,
  transitionStatus,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import { formatBytes, formatDateTime, summarizeDetails } from '../lib/format'
import type { AnalysisResults, CasePriority, CaseStatus, EvidenceSummary } from '../types/api'
import type { UseQueryResult } from '@tanstack/react-query'

type TabId = 'overview' | 'evidence' | 'analysis' | 'findings' | 'timeline' | 'reports' | 'activity'

export function CaseDetailsPage() {
  const params = useParams()
  const caseId = Number(params.caseId)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { toast } = useToast()

  const [tab, setTab] = useState<TabId>('overview')
  const [editing, setEditing] = useState(false)
  const [statusDialog, setStatusDialog] = useState(false)
  const [deleteDialog, setDeleteDialog] = useState(false)

  const detail = useQuery({
    queryKey: ['case', caseId],
    queryFn: ({ signal }) => casesApi.get(caseId, signal),
    enabled: Number.isInteger(caseId) && caseId > 0,
  })

  const history = useQuery({
    queryKey: ['case-history', caseId],
    queryFn: () => casesApi.history(caseId, { pageSize: 50 }),
    enabled: Number.isInteger(caseId) && caseId > 0 && tab === 'activity',
  })

  const caseEvidence = useQuery({
    queryKey: ['case-evidence', caseId],
    queryFn: ({ signal }) => evidenceApi.list(caseId, { pageSize: 20 }, signal),
    enabled: Number.isInteger(caseId) && caseId > 0 && tab === 'evidence',
  })

  const analysisRuns = useQuery({
    queryKey: ['case-analysis-runs', caseId],
    queryFn: ({ signal }) => analysisApi.listRuns(caseId, { pageSize: 20 }, signal),
    enabled: Number.isInteger(caseId) && caseId > 0 && (tab === 'analysis' || tab === 'findings'),
  })

  const latestCompletedRun = (analysisRuns.data?.items ?? []).find((run) =>
    analysisRunHasResults(run.status),
  )

  const runResults = useQuery({
    queryKey: ['analysis-results', latestCompletedRun?.analysisRunId, 'case-findings'],
    queryFn: ({ signal }) =>
      analysisApi.getResults(latestCompletedRun!.analysisRunId, { pageSize: 100 }, signal),
    enabled: tab === 'findings' && latestCompletedRun !== undefined,
  })

  const remove = useMutation({
    mutationFn: () => casesApi.remove(caseId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['cases'] })
      await queryClient.invalidateQueries({ queryKey: ['dashboard'] })
      toast({ tone: 'success', title: 'Case deleted', description: 'The case was soft-deleted.' })
      navigate('/cases', { replace: true })
    },
    onError: (error) => {
      toast({
        tone: 'error',
        title: 'Could not delete case',
        description: error instanceof ApiError ? error.message : 'Try again.',
      })
    },
  })

  if (!Number.isInteger(caseId) || caseId <= 0) {
    return <ErrorState title="Invalid case" message="The case id in the URL is not valid." />
  }

  if (detail.isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-8 w-64" />
        <Skeleton className="h-24 w-full" />
        <Skeleton className="h-64 w-full" />
      </div>
    )
  }

  if (detail.isError || !detail.data) {
    const notFound = detail.error instanceof ApiError && detail.error.status === 404
    return (
      <Card>
        <ErrorState
          title={notFound ? 'Case not found' : 'Could not load this case'}
          message={
            notFound
              ? 'This case does not exist or you do not have access to it.'
              : detail.error instanceof Error
                ? detail.error.message
                : 'Try again.'
          }
          onRetry={notFound ? undefined : () => void detail.refetch()}
        />
      </Card>
    )
  }

  const data = detail.data
  const item = data.case
  const can = data.permissions

  const tabs = [
    { id: 'overview', label: 'Overview' },
    { id: 'evidence', label: 'Evidence' },
    { id: 'analysis', label: 'Analysis' },
    { id: 'findings', label: 'Findings' },
    { id: 'timeline', label: 'Timeline' },
    { id: 'reports', label: 'Reports' },
    { id: 'activity', label: 'Activity' },
  ] as const

  return (
    <div>
      <div className="mb-4">
        <Link
          to="/cases"
          className="inline-flex items-center gap-1.5 rounded text-xs font-medium text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
        >
          <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
          Back to cases
        </Link>
      </div>

      <PageHeader
        eyebrow={item.caseNumber}
        title={item.title}
        description={
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone={caseStatusTones[item.status]}>{caseStatusLabels[item.status]}</Badge>
            <Badge tone={casePriorityTones[item.priority]}>{casePriorityLabels[item.priority]}</Badge>
            <span className="text-xs text-muted">{item.workspaceName}</span>
          </div>
        }
        actions={
          <>
            {can.canEdit ? (
              <Button variant="secondary" icon={<Pencil className="h-4 w-4" aria-hidden="true" />} onClick={() => setEditing(true)}>
                Edit
              </Button>
            ) : null}
            {can.canChangeStatus ? (
              <Button
                variant="secondary"
                onClick={() => setStatusDialog(true)}
                disabled={data.availableTransitions.length === 0}
                title={data.availableTransitions.length === 0 ? 'No further transitions are available.' : undefined}
              >
                Change status
              </Button>
            ) : null}
            {can.canAssign ? (
              <Link to={`/cases/${item.id}/assign`}>
                <Button variant="primary" icon={<UserPlus className="h-4 w-4" aria-hidden="true" />}>
                  Assign investigator
                </Button>
              </Link>
            ) : null}
            {can.canDelete ? (
              <Button
                variant="destructive"
                icon={<Trash2 className="h-4 w-4" aria-hidden="true" />}
                onClick={() => setDeleteDialog(true)}
              >
                Delete
              </Button>
            ) : null}
          </>
        }
      />

      <Tabs items={tabs.map((t) => ({ ...t }))} value={tab} onChange={(id) => setTab(id as TabId)} label="Case sections" />

      <div className="mt-4">
        {tab === 'overview' ? <OverviewTab item={item} /> : null}
        {tab === 'activity' ? (
          <ActivityTab
            isLoading={history.isLoading}
            isError={history.isError}
            error={history.error}
            items={history.data?.items ?? []}
            onRetry={() => void history.refetch()}
          />
        ) : null}
        {tab === 'evidence' ? (
          <CaseEvidenceTab
            isLoading={caseEvidence.isLoading}
            isError={caseEvidence.isError}
            error={caseEvidence.error}
            items={caseEvidence.data?.items ?? []}
            caseId={item.id}
            onRetry={() => void caseEvidence.refetch()}
          />
        ) : null}
        {tab === 'analysis' ? (
          <CaseAnalysisTab
            isLoading={analysisRuns.isLoading}
            isError={analysisRuns.isError}
            error={analysisRuns.error}
            items={analysisRuns.data?.items ?? []}
            caseId={item.id}
            onRetry={() => void analysisRuns.refetch()}
          />
        ) : null}
        {tab === 'findings' ? (
          <CaseFindingsTab
            runsLoading={analysisRuns.isLoading}
            runsError={analysisRuns.error}
            hasCompletedRun={latestCompletedRun !== undefined}
            results={runResults}
            runId={latestCompletedRun?.analysisRunId}
            onRetryRuns={() => void analysisRuns.refetch()}
            onRetryResults={() => void runResults.refetch()}
          />
        ) : null}
        {tab === 'timeline' ? (
          <PendingModuleTab
            title="Incident timeline"
            description="The incident timeline is generated by analysis runs for this case. Open the timeline page to view its events."
            to="/timeline"
          />
        ) : null}
        {tab === 'reports' ? (
          <PendingModuleTab
            title="Reports"
            description="Generate versioned reports from this case's evidence, analysis runs, findings and timeline."
            to="/reports"
          />
        ) : null}
      </div>

      <EditCaseDialog key={`edit-${String(editing)}-${item.rowVersion}`} open={editing}
        onClose={() => setEditing(false)}
        caseId={item.id}
        title={item.title}
        description={item.description}
        referenceNumber={item.referenceNumber}
        priority={item.priority}
        tags={item.tags}
        rowVersion={item.rowVersion}
        onSaved={async () => {
          setEditing(false)
          await queryClient.invalidateQueries({ queryKey: ['case', caseId] })
          await queryClient.invalidateQueries({ queryKey: ['cases'] })
        }}
      />

      <StatusDialog key={`status-${String(statusDialog)}-${item.rowVersion}`} open={statusDialog}
        onClose={() => setStatusDialog(false)}
        caseId={item.id}
        currentStatus={item.status}
        rowVersion={item.rowVersion}
        transitions={data.availableTransitions}
        onSaved={async () => {
          setStatusDialog(false)
          await queryClient.invalidateQueries({ queryKey: ['case', caseId] })
          await queryClient.invalidateQueries({ queryKey: ['cases'] })
          await queryClient.invalidateQueries({ queryKey: ['dashboard'] })
        }}
      />

      <Dialog
        open={deleteDialog}
        onClose={() => setDeleteDialog(false)}
        title="Delete case"
        description="This soft-deletes the case. It will disappear from case lists and reads. Audit rows remain."
        footer={
          <>
            <Button variant="ghost" onClick={() => setDeleteDialog(false)}>Cancel</Button>
            <Button variant="destructive" loading={remove.isPending} onClick={() => remove.mutate()}>
              Delete case
            </Button>
          </>
        }
      >
        <p className="text-sm text-muted">
          Delete <span className="font-medium text-ink">{item.title}</span> ({item.caseNumber})? This action is
          restricted to supervisors and is recorded in the audit log.
        </p>
      </Dialog>
    </div>
  )
}
function OverviewTab({ item }: { item: import("../types/api").CaseSummary }) {
  const steps: StepItem[] = useMemo(() => {
    const status = item.status
    const afterOpen = status >= 1
    const done = status >= 3
    return [
      { id: "evidence", label: "Evidence collection", state: "unavailable" },
      { id: "analysis", label: "Forensic analysis", state: "unavailable" },
      { id: "artifacts", label: "Artifact extraction", state: "unavailable" },
      { id: "correlation", label: "Correlation", state: "unavailable" },
      { id: "review", label: "Findings review", state: afterOpen ? (done ? "complete" : "current") : "upcoming" },
      { id: "report", label: "Report generation", state: done ? "upcoming" : "unavailable" },
    ]
  }, [item.status])

  return (
    <div className="grid gap-4 xl:grid-cols-[minmax(0,1.3fr)_minmax(0,0.7fr)]">
      <div className="space-y-4">
        <Card>
          <CardHeader
            title="Case overview"
            description="Real case metadata from the backend. Evidence, analysis and findings live in their own tabs."
          />
          <CardBody className="space-y-4">
            <div>
              <p className="text-[11px] font-semibold uppercase tracking-wider text-muted">Description</p>
              <p className="mt-1 whitespace-pre-wrap text-sm text-ink">
                {item.description || <span className="text-muted">No description provided.</span>}
              </p>
            </div>
            <div className="border-t border-line pt-4">
              <p className="mb-3 text-[11px] font-semibold uppercase tracking-wider text-muted">Workflow</p>
              <Stepper steps={steps} label="Case workflow" />
              <p className="mt-3 text-[11px] text-muted">
                Steps are driven by real case status and backend availability. No fake progress is shown.
              </p>
            </div>
          </CardBody>
        </Card>

        <div className="grid gap-4 md:grid-cols-3">
          <UnavailableMetric title="Evidence" value="See Evidence tab" detail="Uploaded images, hashes and custody for this case." />
          <UnavailableMetric title="Analysis runs" value="See Analysis tab" detail="Volatility pipeline executions and scores." />
          <UnavailableMetric title="Findings" value="See Findings tab" detail="Advisory findings from the latest completed run." />
        </div>
      </div>

      <div className="space-y-4">
        <Card>
          <CardHeader title="Case details" />
          <CardBody className="space-y-3">
            <DetailRow icon={<Hash className="h-3.5 w-3.5" />} label="Case number" value={<span className="font-mono text-xs">{item.caseNumber}</span>} />
            <DetailRow icon={<FileText className="h-3.5 w-3.5" />} label="Reference" value={item.referenceNumber || "—"} />
            <DetailRow icon={<Calendar className="h-3.5 w-3.5" />} label="Created" value={formatDateTime(item.createdAtUtc)} />
            <DetailRow icon={<Clock3 className="h-3.5 w-3.5" />} label="Updated" value={formatDateTime(item.updatedAtUtc)} />
            <DetailRow icon={<ShieldAlert className="h-3.5 w-3.5" />} label="Closed" value={item.closedAtUtc ? formatDateTime(item.closedAtUtc) : "—"} />
            <DetailRow icon={<UserPlus className="h-3.5 w-3.5" />} label="Created by" value={item.createdByName} />
          </CardBody>
        </Card>

        <Card>
          <CardHeader
            title="Assigned investigators"
            description={item.assignedInvestigators.length === 0 ? "No active assignments." : `${item.assignedInvestigators.length} active`}
            actions={<span className="text-[10px] uppercase tracking-wide text-muted">Supervisor action</span>}
          />
          <CardBody className="p-0">
            {item.assignedInvestigators.length === 0 ? (
              <div className="px-4 py-5 text-sm text-muted">No investigator is assigned to this case.</div>
            ) : (
              <ul className="divide-y divide-line/70">
                {item.assignedInvestigators.map((assignee) => (
                  <li key={assignee.userId} className="flex items-center justify-between gap-3 px-4 py-3">
                    <div>
                      <p className="text-sm font-medium text-ink">{assignee.name}</p>
                      <p className="text-[11px] text-muted">Assigned {formatDateTime(assignee.assignedAtUtc)}</p>
                    </div>
                    <span className="font-mono text-[10px] text-muted">#{assignee.userId}</span>
                  </li>
                ))}
              </ul>
            )}
          </CardBody>
        </Card>

        <Card>
          <CardHeader title="Tags" />
          <CardBody>
            {item.tags.length === 0 ? (
              <p className="text-sm text-muted">No tags.</p>
            ) : (
              <div className="flex flex-wrap gap-2">
                {item.tags.map((tag) => (
                  <span key={tag} className="rounded border border-line bg-surface-2 px-2 py-1 font-mono text-[10px] text-muted">
                    {tag}
                  </span>
                ))}
              </div>
            )}
          </CardBody>
        </Card>
      </div>
    </div>
  )
}

function DetailRow({ icon, label, value }: { icon: import("react").ReactNode; label: string; value: import("react").ReactNode }) {
  return (
    <div className="flex items-start justify-between gap-4 border-b border-line/60 pb-3 last:border-b-0 last:pb-0">
      <span className="flex items-center gap-2 text-xs text-muted">
        <span className="text-muted">{icon}</span>
        {label}
      </span>
      <span className="text-right text-sm text-ink">{value}</span>
    </div>
  )
}

function UnavailableMetric({ title, value, detail }: { title: string; value: string; detail: string }) {
  return (
    <div className="surface-panel p-4">
      <p className="text-[11px] font-semibold uppercase tracking-wider text-muted">{title}</p>
      <p className="mt-2 text-sm font-medium text-muted">{value}</p>
      <p className="mt-1 text-[11px] text-muted">{detail}</p>
    </div>
  )
}

function ActivityTab({ isLoading, isError, error, items, onRetry }: { isLoading: boolean; isError: boolean; error: unknown; items: import("../types/api").CaseHistoryItem[]; onRetry: () => void }) {
  if (isLoading) {
    return <Card><CardBody className="space-y-3">{Array.from({ length: 5 }).map((_, index) => <Skeleton key={index} className="h-10 w-full" />)}</CardBody></Card>
  }
  if (isError) {
    return <Card><ErrorState title="Could not load case history" message={error instanceof Error ? error.message : "Try again."} onRetry={onRetry} /></Card>
  }
  return (
    <Card>
      <CardHeader title="Activity" description="Append-only audit events for this case. The API returns read-only history; no event can be edited or deleted." />
      <Table minWidth="min-w-[760px]" label="Case activity">
        <thead><tr><Th>Action</Th><Th>Actor</Th><Th>When</Th><Th>Details</Th></tr></thead>
        <tbody>
          {items.length === 0 ? (
            <TableStateRow colSpan={4}><EmptyState title="No activity recorded" description="Actions on this case will appear here." /></TableStateRow>
          ) : items.map((event) => (
            <tr key={event.id}>
              <Td><span className="font-medium text-ink">{auditActionLabel(event.action)}</span></Td>
              <Td className="text-muted">{event.actorName ?? "System"}</Td>
              <Td className="font-mono text-[11px] text-muted">{formatDateTime(event.createdAtUtc)}</Td>
              <Td className="max-w-sm break-words text-xs text-muted">{summarizeDetails(event.detailsJson) ?? "—"}</Td>
            </tr>
          ))}
        </tbody>
      </Table>
    </Card>
  )
}

function CaseEvidenceTab({
  isLoading,
  isError,
  error,
  items,
  caseId,
  onRetry,
}: {
  isLoading: boolean
  isError: boolean
  error: unknown
  items: EvidenceSummary[]
  caseId: number
  onRetry: () => void
}) {
  if (isLoading) {
    return <Card><CardBody className="space-y-3">{Array.from({ length: 4 }).map((_, index) => <Skeleton key={index} className="h-10 w-full" />)}</CardBody></Card>
  }
  if (isError) {
    return <Card><ErrorState title="Could not load evidence" message={error instanceof Error ? error.message : "Try again."} onRetry={onRetry} /></Card>
  }
  return (
    <Card>
      <CardHeader
        title="Evidence"
        description="Uploaded memory images for this case. Open an item for hash, custody and lifecycle details."
        actions={
          <Link to={`/evidence/upload?caseId=${caseId}`}>
            <Button size="sm" variant="primary" icon={<Upload className="h-3.5 w-3.5" aria-hidden="true" />}>
              Upload evidence
            </Button>
          </Link>
        }
      />
      <Table minWidth="min-w-[860px]" label="Case evidence">
        <thead><tr><Th>Evidence</Th><Th>Type</Th><Th>Size</Th><Th>Status</Th><Th>Uploaded</Th><Th>By</Th></tr></thead>
        <tbody>
          {items.length === 0 ? (
            <TableStateRow colSpan={6}>
              <EmptyState
                title="No evidence in this case"
                description="Upload a memory image to begin the forensic workflow."
                action={
                  <Link to={`/evidence/upload?caseId=${caseId}`}>
                    <Button size="sm" variant="primary">Upload evidence</Button>
                  </Link>
                }
              />
            </TableStateRow>
          ) : items.map((item) => (
            <tr key={item.id}>
              <Td>
                <Link to={`/evidence/${item.id}`} className="block rounded focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent">
                  <span className="block font-mono text-xs font-medium text-ink hover:text-accent">{item.fileName}</span>
                  <span className="mt-0.5 block font-mono text-[10px] text-muted">EVO-{item.id}</span>
                </Link>
              </Td>
              <Td className="text-xs text-muted">{evidenceTypeLabels[item.evidenceType]}</Td>
              <Td className="font-mono text-xs">{formatBytes(item.sizeBytes)}</Td>
              <Td><Badge tone={evidenceStatusTones[item.evidenceStatus]}>{evidenceStatusLabels[item.evidenceStatus]}</Badge></Td>
              <Td className="font-mono text-[11px] text-muted">{formatDateTime(item.uploadedAtUtc)}</Td>
              <Td className="text-xs text-muted">{item.uploadedByName || '—'}</Td>
            </tr>
          ))}
        </tbody>
      </Table>
    </Card>
  )
}

function CaseAnalysisTab({
  isLoading,
  isError,
  error,
  items,
  caseId,
  onRetry,
}: {
  isLoading: boolean
  isError: boolean
  error: unknown
  items: import('../types/api').AnalysisRunSummary[]
  caseId: number
  onRetry: () => void
}) {
  if (isLoading) {
    return <Card><CardBody className="space-y-3">{Array.from({ length: 4 }).map((_, index) => <Skeleton key={index} className="h-10 w-full" />)}</CardBody></Card>
  }
  if (isError) {
    return <Card><ErrorState title="Could not load analysis runs" message={error instanceof Error ? error.message : "Try again."} onRetry={onRetry} /></Card>
  }
  return (
    <Card>
      <CardHeader
        title="Analysis runs"
        description="Volatility pipeline executions for this case's evidence. Open a run for stages, plugins and results."
        actions={
          <Link to={`/investigations`}>
            <Button size="sm" variant="secondary" icon={<Microscope className="h-3.5 w-3.5" aria-hidden="true" />}>
              All investigations
            </Button>
          </Link>
        }
      />
      <Table minWidth="min-w-[860px]" label="Case analysis runs">
        <thead><tr><Th>Run</Th><Th>Evidence</Th><Th>Attempt</Th><Th>Status</Th><Th>Score</Th><Th>Created</Th><Th>Completed</Th></tr></thead>
        <tbody>
          {items.length === 0 ? (
            <TableStateRow colSpan={7}>
              <EmptyState
                title="No analysis runs yet"
                description="Start an analysis from an uploaded evidence item."
                action={
                  <Link to={`/evidence?caseId=${caseId}`}>
                    <Button size="sm" variant="primary">Open evidence</Button>
                  </Link>
                }
                icon={<Microscope className="h-6 w-6" />}
              />
            </TableStateRow>
          ) : items.map((run) => (
            <tr key={run.analysisRunId}>
              <Td>
                <Link to={`/analysis-runs/${run.analysisRunId}`} className="rounded font-mono text-xs font-medium text-ink hover:text-accent focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent">
                  RUN-{run.analysisRunId}
                </Link>
              </Td>
              <Td><Link to={`/evidence/${run.evidenceId}`} className="rounded font-mono text-xs text-muted hover:text-accent">EVO-{run.evidenceId}</Link></Td>
              <Td className="font-mono text-xs text-muted">#{run.attemptNumber}</Td>
              <Td><Badge tone={analysisRunStatusTones[run.status]}>{analysisRunStatusLabels[run.status]}</Badge></Td>
              <Td className="font-mono text-xs text-muted">
                {run.aiBlendedScore !== null ? `${run.aiBlendedScore}/100` : run.deterministicScore !== null ? `${run.deterministicScore}/100` : '—'}
              </Td>
              <Td className="font-mono text-[11px] text-muted">{formatDateTime(run.createdAtUtc)}</Td>
              <Td className="font-mono text-[11px] text-muted">{run.completedAtUtc ? formatDateTime(run.completedAtUtc) : '—'}</Td>
            </tr>
          ))}
        </tbody>
      </Table>
    </Card>
  )
}

function CaseFindingsTab({
  runsLoading,
  runsError,
  hasCompletedRun,
  results,
  runId,
  onRetryRuns,
  onRetryResults,
}: {
  runsLoading: boolean
  runsError: unknown
  hasCompletedRun: boolean
  results: UseQueryResult<AnalysisResults>
  runId: number | undefined
  onRetryRuns: () => void
  onRetryResults: () => void
}) {
  if (runsLoading) {
    return <Card><CardBody className="space-y-3">{Array.from({ length: 4 }).map((_, index) => <Skeleton key={index} className="h-16 w-full" />)}</CardBody></Card>
  }
  if (runsError) {
    return <Card><ErrorState title="Could not load analysis runs" message={runsError instanceof Error ? runsError.message : "Try again."} onRetry={onRetryRuns} /></Card>
  }
  if (!hasCompletedRun) {
    return (
      <Card>
        <EmptyState
          title="No completed analysis"
          description="Advisory findings appear after a Volatility run completes. Start an analysis from the Evidence tab."
          icon={<FileText className="h-6 w-6" />}
        />
      </Card>
    )
  }
  if (results.isError) {
    return <Card><ErrorState title="Could not load findings" message={results.error instanceof Error ? results.error.message : "Try again."} onRetry={onRetryResults} /></Card>
  }
  if (results.isLoading || !results.data) {
    return <Card><CardBody className="space-y-3">{Array.from({ length: 4 }).map((_, index) => <Skeleton key={index} className="h-16 w-full" />)}</CardBody></Card>
  }

  const findings = results.data.findings
  return (
    <Card>
      <CardHeader
        title="Advisory findings"
        description={`From RUN-${runId}. AI/rule output is advisory — nothing is confirmed until an investigator reviews it.`}
        actions={<Badge tone="medium">Advisory</Badge>}
      />
      {findings.length === 0 ? (
        <EmptyState title="No findings in this run" description="The completed run produced no advisory findings." />
      ) : (
        <ul className="divide-y divide-line/70">
          {findings.map((finding) => (
            <li key={finding.findingId} className="px-4 py-3">
              <div className="flex flex-wrap items-center gap-2">
                <Badge tone={findingSeverityTones[finding.severity]}>{findingSeverityLabels[finding.severity]}</Badge>
                <Badge tone={verificationStatusTones[finding.verificationStatus]}>{verificationStatusLabels[finding.verificationStatus]}</Badge>
                <span className="ml-auto font-mono text-[11px] text-muted">risk {finding.riskScore}</span>
              </div>
              <p className="mt-1 text-sm font-medium text-ink">{finding.title}</p>
              <p className="mt-0.5 line-clamp-2 text-xs text-muted">{finding.description}</p>
              {runId ? (
                <Link to={`/analysis-runs/${runId}`} className="mt-1 inline-block text-[11px] font-medium text-accent hover:underline">
                  Open run results
                </Link>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}

function PendingModuleTab({ title, description, to }: { title: string; description: string; to: string }) {
  return (
    <Card>
      <CardBody className="space-y-3">
        <InlineNotice tone="neutral" title={title}>
          {description}
        </InlineNotice>
        <Link to={to} className="inline-block">
          <Button size="sm" variant="secondary">Open {title.toLowerCase()} page</Button>
        </Link>
      </CardBody>
    </Card>
  )
}

function EditCaseDialog({ open, onClose, caseId, title, description, referenceNumber, priority, tags, rowVersion, onSaved }: { open: boolean; onClose: () => void; caseId: number; title: string; description: string | null; referenceNumber: string | null; priority: CasePriority; tags: string[]; rowVersion: string; onSaved: () => Promise<void> }) {
  const { toast } = useToast()
  const [nextTitle, setNextTitle] = useState(title)
  const [nextDescription, setNextDescription] = useState(description ?? "")
  const [nextReference, setNextReference] = useState(referenceNumber ?? "")
  const [nextPriority, setNextPriority] = useState<CasePriority>(priority)
  const [nextTags, setNextTags] = useState(tags.join(", "))
  const [error, setError] = useState<string | null>(null)

  const save = useMutation({
    mutationFn: () => casesApi.update(caseId, {
      title: nextTitle.trim(),
      description: nextDescription.trim() || null,
      referenceNumber: nextReference.trim() || null,
      priority: nextPriority,
      tags: nextTags.split(",").map((t) => t.trim()).filter(Boolean),
      rowVersion,
    }),
    onSuccess: async () => {
      toast({ tone: "success", title: "Case updated" })
      await onSaved()
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 409) {
        setError(err.problem?.detail ?? "This case was changed by someone else. Reload the case and try again.")
        return
      }
      setError(err instanceof ApiError ? err.message : "Could not save the case.")
    },
  })

  return (
    <Dialog open={open} onClose={onClose} title="Edit case" description="Changes are saved with optimistic concurrency. A stale version is rejected." width="lg"
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button variant="primary" loading={save.isPending} onClick={() => { setError(null); if (!nextTitle.trim()) { setError("Title is required."); return; } save.mutate() }}>Save changes</Button></>}>
      <div className="space-y-4">
        {error ? <div role="alert" className="rounded border border-critical/60 bg-critical/10 px-3 py-2 text-xs text-critical">{error}</div> : null}
        <Field label="Title" htmlFor="edit-title" required><TextInput id="edit-title" value={nextTitle} onChange={(e) => setNextTitle(e.target.value)} maxLength={300} /></Field>
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Reference number" htmlFor="edit-ref"><TextInput id="edit-ref" value={nextReference} onChange={(e) => setNextReference(e.target.value)} maxLength={64} /></Field>
          <Field label="Priority" htmlFor="edit-priority" required>
            <Select id="edit-priority" value={String(nextPriority)} onChange={(e) => setNextPriority(Number(e.target.value) as CasePriority)}>
              <option value="0">Low</option><option value="1">Medium</option><option value="2">High</option><option value="3">Critical</option>
            </Select>
          </Field>
        </div>
        <Field label="Description" htmlFor="edit-description"><TextArea id="edit-description" rows={4} value={nextDescription} onChange={(e) => setNextDescription(e.target.value)} maxLength={4000} /></Field>
        <Field label="Tags" htmlFor="edit-tags" hint="Comma-separated."><TextInput id="edit-tags" value={nextTags} onChange={(e) => setNextTags(e.target.value)} /></Field>
      </div>
    </Dialog>
  )
}

function StatusDialog({ open, onClose, caseId, currentStatus, rowVersion, transitions, onSaved }: { open: boolean; onClose: () => void; caseId: number; currentStatus: CaseStatus; rowVersion: string; transitions: string[]; onSaved: () => Promise<void> }) {
  const { toast } = useToast()
  const [selected, setSelected] = useState("")
  const [error, setError] = useState<string | null>(null)
  const options = transitions.map((name) => ({ name, value: transitionStatus(name) })).filter((o): o is { name: string; value: CaseStatus } => o.value !== null)

  const save = useMutation({
    mutationFn: () => casesApi.changeStatus(caseId, Number(selected), rowVersion),
    onSuccess: async () => { toast({ tone: "success", title: "Case status updated" }); await onSaved() },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 409) {
        setError(err.problem?.detail ?? "The case was changed by someone else. Reload and try again.")
        return
      }
      setError(err instanceof ApiError ? err.message : "Could not change the status.")
    },
  })

  return (
    <Dialog open={open} onClose={onClose} title="Change status" description={`Current status: ${caseStatusLabels[currentStatus]}. Only allowed transitions are shown.`}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button variant="primary" loading={save.isPending} disabled={!selected} onClick={() => { setError(null); save.mutate() }}>Update status</Button></>}>
      <div className="space-y-4">
        {error ? <div role="alert" className="rounded border border-critical/60 bg-critical/10 px-3 py-2 text-xs text-critical">{error}</div> : null}
        {options.length === 0 ? <p className="text-sm text-muted">No further transitions are available.</p> : (
          <Field label="New status" htmlFor="next-status" required>
            <Select id="next-status" value={selected} onChange={(e) => setSelected(e.target.value)}>
              <option value="">Select a status</option>
              {options.map((option) => <option key={option.name} value={String(option.value)}>{caseStatusLabels[option.value]}</option>)}
            </Select>
          </Field>
        )}
        <InlineNotice tone="neutral" title="Audit">Status changes are recorded in the case history. Closing a case records its close time.</InlineNotice>
      </div>
    </Dialog>
  )
}



