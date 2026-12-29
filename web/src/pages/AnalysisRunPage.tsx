import { useState } from 'react'
import type { ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { UseQueryResult } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import {
  ArrowLeft,
  Ban,
  ChevronRight,
  CircleAlert,
  FileSearch,
  ListChecks,
  RotateCcw,
} from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { casesApi } from '../api/cases'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Dialog } from '../components/ui/Dialog'
import { Select } from '../components/ui/Form'
import { InlineNotice, ErrorState, Skeleton } from '../components/ui/Feedback'
import { Tabs } from '../components/ui/Tabs'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import { useToast } from '../components/ui/Toast'
import { ProgressBar } from './InvestigationsPage'
import {
  analysisRunHasResults,
  analysisRunIsActive,
  analysisRunStatusLabels,
  analysisRunStatusTones,
  analysisStageLabels,
  analysisStageStatusLabels,
  artifactTypeLabels,
  artifactTypeValues,
  findingSeverityLabels,
  findingSeverityTones,
  pluginRunStatusLabels,
  pluginRunStatusTones,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import { formatDateTime, truncate } from '../lib/format'
import { ApiError } from '../lib/http'
import type {
  AnalysisResults,
  AnalysisStageStatus,
  NormalizedArtifact,
  NormalizedArtifactType,
} from '../types/api'
import { cn } from '../lib/cn'

const stageStatusTone: Record<AnalysisStageStatus, string> = {
  0: 'border-line bg-surface-2 text-muted',
  1: 'border-accent bg-accent/10 text-accent',
  2: 'border-status-success bg-status-success/10 text-status-success',
  3: 'border-status-critical bg-status-critical/10 text-status-critical',
  4: 'border-dashed border-line bg-transparent text-muted/70',
}

export function AnalysisRunPage() {
  const { runId: runIdParam } = useParams()
  const runId = Number(runIdParam)
  const queryClient = useQueryClient()
  const { toast } = useToast()
  const [section, setSection] = useState<'overview' | 'results'>('overview')
  const [artifactType, setArtifactType] = useState<NormalizedArtifactType | undefined>(undefined)
  const [artifactSearch, setArtifactSearch] = useState('')
  const [cancelOpen, setCancelOpen] = useState(false)
  const [expandedArtifact, setExpandedArtifact] = useState<number | null>(null)

  const valid = Number.isInteger(runId) && runId > 0

  const status = useQuery({
    queryKey: ['analysis-run', runId],
    queryFn: ({ signal }) => analysisApi.getStatus(runId, signal),
    enabled: valid,
    refetchInterval: (query) =>
      query.state.data && analysisRunIsActive(query.state.data.status) ? 4000 : false,
  })

  const run = status.data
  const canShowResults = run ? analysisRunHasResults(run.status) : false

  const results = useQuery({
    queryKey: ['analysis-results', runId, artifactType, artifactSearch],
    queryFn: ({ signal }) =>
      analysisApi.getResults(runId, {
        artifactType,
        search: artifactSearch.trim() || undefined,
        pageSize: 100,
      }, signal),
    enabled: valid && canShowResults && section === 'results',
  })

  const caseQuery = useQuery({
    queryKey: ['case', run?.caseId],
    queryFn: ({ signal }) => casesApi.get(run!.caseId, signal),
    enabled: run !== undefined,
  })

  const cancel = useMutation({
    mutationFn: () => analysisApi.cancel(runId),
    onSuccess: async () => {
      setCancelOpen(false)
      await queryClient.invalidateQueries({ queryKey: ['analysis-run', runId] })
      await queryClient.invalidateQueries({ queryKey: ['analysis-runs'] })
      toast({ tone: 'success', title: 'Cancellation requested', description: 'The run will stop at the next safe point.' })
    },
    onError: (error) => toast({ tone: 'error', title: 'Could not cancel', description: message(error) }),
  })

  const retry = useMutation({
    mutationFn: () => analysisApi.retry(runId),
    onSuccess: async (data) => {
      await queryClient.invalidateQueries({ queryKey: ['analysis-run', runId] })
      await queryClient.invalidateQueries({ queryKey: ['analysis-runs'] })
      toast({ tone: 'success', title: 'Retry queued', description: data.message })
    },
    onError: (error) => toast({ tone: 'error', title: 'Retry failed', description: message(error) }),
  })

  if (!valid) {
    return <ErrorState title="Invalid run" message="The analysis run id in the URL is not valid." />
  }

  if (status.isError) {
    const notFound = status.error instanceof ApiError && status.error.isNotFound
    return (
      <div>
        <PageHeader title="Analysis run" />
        <ErrorState
          title={notFound ? 'Analysis run not found' : 'Could not load the run'}
          message={notFound ? 'It does not exist or is outside your case scope.' : message(status.error)}
          onRetry={notFound ? undefined : () => void status.refetch()}
        />
      </div>
    )
  }

  if (status.isLoading || !run) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-8 w-72" />
        <Skeleton className="h-40 w-full" />
        <Skeleton className="h-64 w-full" />
      </div>
    )
  }

  const active = analysisRunIsActive(run.status)
  const caseLabel = caseQuery.data?.case.caseNumber ?? `Case #${run.caseId}`

  return (
    <div>
      <div className="mb-4">
        <Link
          to={`/cases/${run.caseId}`}
          className="inline-flex items-center gap-1.5 rounded text-xs font-medium text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
        >
          <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
          Back to {caseLabel}
        </Link>
      </div>

      <PageHeader
        eyebrow={`Analysis run RUN-${run.analysisRunId}`}
        title="Analysis status"
        description={
          <span className="flex flex-wrap items-center gap-2">
            <Badge tone={analysisRunStatusTones[run.status]} dot>
              {analysisRunStatusLabels[run.status]}
            </Badge>
            <span>
              Evidence <Link className="font-mono text-accent hover:underline" to={`/evidence/${run.evidenceId}`}>EVO-{run.evidenceId}</Link>
              {' · '}attempt #{run.attemptNumber}
              {' · '}created {formatDateTime(run.createdAtUtc)}
            </span>
          </span>
        }
        actions={
          <>
            {active ? (
              <Button variant="destructive" icon={<Ban className="h-4 w-4" aria-hidden="true" />} onClick={() => setCancelOpen(true)}>
                Cancel run
              </Button>
            ) : null}
            {(run.status === 4 || run.status === 5) ? (
              <Button
                variant="primary"
                icon={<RotateCcw className="h-4 w-4" aria-hidden="true" />}
                loading={retry.isPending}
                onClick={() => retry.mutate()}
              >
                Retry analysis
              </Button>
            ) : null}
          </>
        }
      />

      {run.failureReason ? (
        <div className="mb-4">
          <InlineNotice tone="critical" title="Run failure reason">
            {run.failureReason}
          </InlineNotice>
        </div>
      ) : null}

      <Tabs
        label="Run sections"
        value={section}
        onChange={(id) => setSection(id as 'overview' | 'results')}
        items={[
          { id: 'overview', label: 'Pipeline' },
          {
            id: 'results',
            label: 'Results',
            disabled: !canShowResults,
            hint: canShowResults ? undefined : 'Results are available once the run completes.',
          },
        ]}
      />

      <div className="mt-4">
        {section === 'overview' ? (
          <div className="grid gap-4 xl:grid-cols-[minmax(0,1.2fr)_minmax(0,0.8fr)]">
            <Card>
              <CardHeader
                title="Pipeline stages"
                description="The five real stages of the run. Timestamps and errors come from the backend; no percentage is fabricated."
              />
              <CardBody>
                {active ? (
                  <div className="mb-4">
                    <div className="mb-1.5 flex items-center justify-between text-xs text-muted">
                      <span>Reported progress</span>
                      <span className="font-mono text-ink">{run.progressPercent}%</span>
                    </div>
                    <ProgressBar percent={run.progressPercent} />
                  </div>
                ) : null}
                <ol className="space-y-3">
                  {run.stages.map((stage) => (
                    <li key={stage.stage} className="flex items-start gap-3">
                      <span
                        className={cn(
                          'mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full border text-[11px] font-semibold',
                          stageStatusTone[stage.status],
                        )}
                      >
                        {stage.status === 2 ? '✓' : stage.stage + 1}
                      </span>
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <p className="text-sm font-medium text-ink">{analysisStageLabels[stage.stage]}</p>
                          <Badge tone={stage.status === 2 ? 'success' : stage.status === 3 ? 'critical' : stage.status === 1 ? 'accent' : 'neutral'}>
                            {analysisStageStatusLabels[stage.status]}
                          </Badge>
                        </div>
                        <p className="mt-0.5 text-[11px] text-muted">
                          {stage.startedAtUtc ? `Started ${formatDateTime(stage.startedAtUtc)}` : 'Not started'}
                          {stage.completedAtUtc ? ` · completed ${formatDateTime(stage.completedAtUtc)}` : ''}
                        </p>
                        {stage.errorMessage ? (
                          <p className="mt-1 break-words font-mono text-[11px] text-critical">{stage.errorMessage}</p>
                        ) : null}
                      </div>
                    </li>
                  ))}
                </ol>
              </CardBody>
            </Card>

            <div className="space-y-4">
              <Card>
                <CardHeader title="Run details" />
                <CardBody>
                  <dl className="space-y-2 text-xs">
                    <Row label="Run" value={<span className="font-mono">RUN-{run.analysisRunId}</span>} />
                    <Row label="Evidence" value={<Link className="font-mono text-accent hover:underline" to={`/evidence/${run.evidenceId}`}>EVO-{run.evidenceId}</Link>} />
                    <Row label="Case" value={<Link className="text-accent hover:underline" to={`/cases/${run.caseId}`}>{caseLabel}</Link>} />
                    <Row label="Attempt" value={`#${run.attemptNumber}`} />
                    <Row label="Started" value={formatDateTime(run.startedAtUtc)} />
                    <Row label="Completed" value={formatDateTime(run.completedAtUtc)} />
                    <Row label="Deterministic score" value={run.deterministicScore !== null ? `${run.deterministicScore} / 100` : '—'} />
                    <Row label="AI-blended score" value={run.aiBlendedScore !== null ? `${run.aiBlendedScore} / 100` : '—'} />
                  </dl>
                </CardBody>
              </Card>

              <Card>
                <CardHeader title="Plugin executions" description="One row per Volatility plugin run inside this analysis." />
                <div className="max-h-96 overflow-y-auto">
                  <Table minWidth="min-w-[560px]" label="Plugin runs">
                    <thead>
                      <tr>
                        <Th>Plugin</Th>
                        <Th>Status</Th>
                        <Th>Rows</Th>
                        <Th>Duration</Th>
                        <Th>Exit</Th>
                      </tr>
                    </thead>
                    <tbody>
                      {run.plugins.length === 0 ? (
                        <TableStateRow colSpan={5}>
                          <p className="px-2 py-6 text-center text-xs text-muted">No plugin executions recorded yet.</p>
                        </TableStateRow>
                      ) : (
                        run.plugins.map((plugin) => (
                          <tr key={plugin.pluginRunId}>
                            <Td>
                              <span className="font-mono text-xs text-ink">{plugin.pluginName}</span>
                              <span className="block font-mono text-[10px] text-muted">{plugin.pluginVersion}</span>
                              {plugin.errorMessage ? (
                                <span className="mt-0.5 block max-w-[220px] truncate text-[10px] text-critical" title={plugin.errorMessage}>
                                  {plugin.errorMessage}
                                </span>
                              ) : null}
                            </Td>
                            <Td>
                              <Badge tone={pluginRunStatusTones[plugin.status]}>
                                {pluginRunStatusLabels[plugin.status]}
                              </Badge>
                            </Td>
                            <Td className="font-mono text-xs">{plugin.rowCount ?? '—'}</Td>
                            <Td className="font-mono text-xs text-muted">
                              {plugin.durationMs !== null ? `${(plugin.durationMs / 1000).toFixed(1)}s` : '—'}
                            </Td>
                            <Td className="font-mono text-xs text-muted">{plugin.exitCode ?? '—'}</Td>
                          </tr>
                        ))
                      )}
                    </tbody>
                  </Table>
                </div>
              </Card>

              {run.rawDumpDeletion && run.rawDumpDeletion.outcome !== 0 ? (
                <Card>
                  <CardHeader title="Raw dump lifecycle" />
                  <CardBody className="text-xs text-muted">
                    <p>
                      Outcome: <span className="font-mono text-ink">{run.rawDumpDeletion.outcome}</span>
                      {run.rawDumpDeletion.deletedAtUtc ? ` · deleted ${formatDateTime(run.rawDumpDeletion.deletedAtUtc)}` : ''}
                    </p>
                    <p className="mt-1">{run.rawDumpDeletion.method}</p>
                    {run.rawDumpDeletion.verification ? (
                      <p className="mt-1">Verification: {run.rawDumpDeletion.verification}</p>
                    ) : null}
                  </CardBody>
                </Card>
              ) : null}
            </div>
          </div>
        ) : (
          <ResultsPanel
            results={results}
            artifactType={artifactType}
            onArtifactType={setArtifactType}
            artifactSearch={artifactSearch}
            onArtifactSearch={setArtifactSearch}
            expandedArtifact={expandedArtifact}
            onToggleArtifact={setExpandedArtifact}
          />
        )}
      </div>

      <Dialog
        open={cancelOpen}
        onClose={() => setCancelOpen(false)}
        title="Cancel this analysis run?"
        description="The run stops at the next safe point. Partial plugin output is retained for audit but no results are produced."
        footer={
          <>
            <Button variant="ghost" onClick={() => setCancelOpen(false)}>Keep running</Button>
            <Button variant="destructive" loading={cancel.isPending} onClick={() => cancel.mutate()}>
              Cancel run
            </Button>
          </>
        }
      />
    </div>
  )
}

function Row({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="flex items-start justify-between gap-4 border-b border-line/60 pb-2 last:border-b-0 last:pb-0">
      <dt className="text-muted">{label}</dt>
      <dd className="text-right text-ink">{value}</dd>
    </div>
  )
}

function message(error: unknown): string {
  return error instanceof Error ? error.message : 'Try again.'
}

function ResultsPanel({
  results,
  artifactType,
  onArtifactType,
  artifactSearch,
  onArtifactSearch,
  expandedArtifact,
  onToggleArtifact,
}: {
  results: UseQueryResult<AnalysisResults>
  artifactType: NormalizedArtifactType | undefined
  onArtifactType: (value: NormalizedArtifactType | undefined) => void
  artifactSearch: string
  onArtifactSearch: (value: string) => void
  expandedArtifact: number | null
  onToggleArtifact: (id: number | null) => void
}) {
  const data = results.data

  if (results.isError) {
    return (
      <Card>
        <ErrorState
          title="Could not load results"
          message={message(results.error)}
          onRetry={() => void results.refetch()}
        />
      </Card>
    )
  }

  if (results.isLoading || !data) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-28 w-full" />
        <Skeleton className="h-64 w-full" />
      </div>
    )
  }

  return (
    <div className="space-y-4">
      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
        <Card>
          <CardHeader title="Score" description="forensiq.score.v1 — deterministic rules plus optional AI confidence." />
          <CardBody>
            {data.score ? (
              <div className="grid gap-4 sm:grid-cols-3">
                <ScoreTile label="Deterministic" value={data.score.deterministicScore} hint="Rule-based, explainable" />
                <ScoreTile
                  label="AI blended"
                  value={data.score.blendedScore}
                  hint={data.score.aiConfidence !== null ? `AI confidence ${data.score.aiConfidence}% weighted at 20%` : 'No AI confidence recorded'}
                />
                <div className="surface-panel p-3">
                  <p className="text-[10px] font-semibold uppercase tracking-wide text-muted">Breakdown</p>
                  <pre className="mt-2 max-h-32 overflow-auto font-mono text-[10px] text-muted">
                    {prettyJson(data.score.breakdownJson)}
                  </pre>
                </div>
              </div>
            ) : (
              <p className="text-sm text-muted">No score was produced for this run.</p>
            )}
          </CardBody>
        </Card>

        <Card>
          <CardHeader
            title="AI summary"
            description="AI interpretation — advisory only. It is not a verified fact and never confirms a finding."
            actions={<Badge tone="accent">AI interpretation</Badge>}
          />
          <CardBody>
            {data.aiSummary ? (
              <p className="whitespace-pre-wrap text-sm leading-relaxed text-ink">{data.aiSummary}</p>
            ) : (
              <p className="text-sm text-muted">No AI summary was produced for this run.</p>
            )}
          </CardBody>
        </Card>
      </div>

      <Card>
        <CardHeader
          title="Advisory findings"
          description={`${data.findings.length} finding(s). All findings are pending investigator review — AI cannot confirm them.`}
          actions={<Badge tone="medium">Advisory</Badge>}
        />
        {data.findings.length === 0 ? (
          <div className="px-4 py-8 text-center text-sm text-muted">
            <ListChecks className="mx-auto mb-2 h-5 w-5 text-muted" aria-hidden="true" />
            No advisory findings were produced by this run.
          </div>
        ) : (
          <ul className="divide-y divide-line/70">
            {data.findings.map((finding) => (
              <li key={finding.findingId} className="px-4 py-3">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge tone={findingSeverityTones[finding.severity]}>{findingSeverityLabels[finding.severity]}</Badge>
                  <Badge tone={verificationStatusTones[finding.verificationStatus]}>
                    {verificationStatusLabels[finding.verificationStatus]}
                  </Badge>
                  {finding.attackTechniqueId ? (
                    <span className="font-mono text-[10px] text-muted">{finding.attackTechniqueId}{finding.attackTactic ? ` · ${finding.attackTactic}` : ''}</span>
                  ) : null}
                  <span className="ml-auto font-mono text-[11px] text-muted">risk {finding.riskScore}</span>
                </div>
                <p className="mt-1.5 text-sm font-medium text-ink">{finding.title}</p>
                <p className="mt-0.5 text-xs leading-relaxed text-muted">{finding.description}</p>
                {finding.evidenceReferences.length > 0 ? (
                  <p className="mt-1 font-mono text-[10px] text-muted">
                    Evidence: {finding.evidenceReferences.map((ref) => truncate(ref, 48)).join(', ')}
                  </p>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card>
        <CardHeader
          title="Normalized artifacts"
          description="Observed artifacts extracted from plugin output. These are data, not conclusions."
          actions={
            <div className="flex items-center gap-2">
              <Badge tone="neutral">{data.artifacts.length} shown</Badge>
            </div>
          }
        />
        <div className="flex flex-wrap items-center gap-3 border-b border-line px-4 py-3">
          <Select
            aria-label="Artifact category"
            value={artifactType === undefined ? 'all' : String(artifactType)}
            onChange={(event) =>
              onArtifactType(event.target.value === 'all' ? undefined : (Number(event.target.value) as NormalizedArtifactType))
            }
            className="h-9 w-52"
          >
            <option value="all">All categories</option>
            {artifactTypeValues.map((value) => (
              <option key={value} value={value}>
                {artifactTypeLabels[value]}
              </option>
            ))}
          </Select>
          <label className="relative ml-auto block w-full sm:w-64">
            <span className="sr-only">Search artifacts</span>
            <FileSearch className="pointer-events-none absolute left-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-muted" aria-hidden="true" />
            <input
              type="search"
              value={artifactSearch}
              onChange={(event) => onArtifactSearch(event.target.value)}
              placeholder="Search name or stable id…"
              className="h-9 w-full rounded border border-line bg-base pl-8 pr-2 text-xs text-ink placeholder:text-muted/70 focus:border-accent focus:outline-none"
            />
          </label>
        </div>
        <ArtifactsTable
          artifacts={data.artifacts}
          isLoading={results.isFetching}
          expandedId={expandedArtifact}
          onToggle={onToggleArtifact}
        />
      </Card>
    </div>
  )
}

function ScoreTile({ label, value, hint }: { label: string; value: number; hint: string }) {
  return (
    <div className="surface-panel p-3">
      <p className="text-[10px] font-semibold uppercase tracking-wide text-muted">{label}</p>
      <p className="mt-1 font-mono text-2xl font-semibold text-ink">
        {value}
        <span className="text-xs text-muted">/100</span>
      </p>
      <p className="mt-1 text-[11px] text-muted">{hint}</p>
    </div>
  )
}

function prettyJson(json: string): string {
  try {
    return JSON.stringify(JSON.parse(json), null, 2)
  } catch {
    return json
  }
}

function ArtifactsTable({
  artifacts,
  isLoading,
  expandedId,
  onToggle,
}: {
  artifacts: NormalizedArtifact[]
  isLoading: boolean
  expandedId: number | null
  onToggle: (id: number | null) => void
}) {
  if (isLoading && artifacts.length === 0) {
    return (
      <div className="space-y-2 p-4">
        {Array.from({ length: 4 }).map((_, index) => (
          <Skeleton key={index} className="h-9 w-full" />
        ))}
      </div>
    )
  }

  return (
    <Table minWidth="min-w-[860px]" label="Normalized artifacts">
      <thead>
        <tr>
          <Th>Artifact</Th>
          <Th>Type</Th>
          <Th>Occurred</Th>
          <Th>Indicators</Th>
          <Th aria-label="Expand" />
        </tr>
      </thead>
      <tbody>
        {artifacts.length === 0 ? (
          <TableStateRow colSpan={5}>
            <p className="px-2 py-8 text-center text-xs text-muted">
              No artifacts match the current filters. Artifact data comes from the normalizer contract.
            </p>
          </TableStateRow>
        ) : (
          artifacts.map((artifact) => {
            const expanded = expandedId === artifact.artifactId
            return (
              <FragmentRow
                key={artifact.artifactId}
                artifact={artifact}
                expanded={expanded}
                onToggle={() => onToggle(expanded ? null : artifact.artifactId)}
              />
            )
          })
        )}
      </tbody>
    </Table>
  )
}

function FragmentRow({
  artifact,
  expanded,
  onToggle,
}: {
  artifact: NormalizedArtifact
  expanded: boolean
  onToggle: () => void
}) {
  return (
    <>
      <tr>
        <Td>
          <button
            type="button"
            onClick={onToggle}
            className="flex items-center gap-1.5 rounded text-left focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            aria-expanded={expanded}
          >
            <ChevronRight className={cn('h-3.5 w-3.5 text-muted transition-transform', expanded && 'rotate-90')} aria-hidden="true" />
            <span>
              <span className="block font-mono text-xs text-ink">{truncate(artifact.name, 64)}</span>
              <span className="block font-mono text-[10px] text-muted">{artifact.stableId}</span>
            </span>
          </button>
        </Td>
        <Td>
          <Badge tone={artifact.isSuspicious ? 'high' : 'neutral'}>
            {artifactTypeLabels[artifact.artifactType]}
          </Badge>
          {artifact.isSuspicious ? <Badge tone="high" className="ml-1">Suspicious</Badge> : null}
        </Td>
        <Td className="font-mono text-[11px] text-muted">{formatDateTime(artifact.occurredAtUtc)}</Td>
        <Td className="max-w-[220px]">
          {artifact.indicators.length === 0 ? (
            <span className="text-xs text-muted">—</span>
          ) : (
            <span className="flex flex-wrap gap-1">
              {artifact.indicators.slice(0, 3).map((indicator) => (
                <span key={indicator} className="rounded border border-line bg-surface-2 px-1.5 py-0.5 font-mono text-[10px] text-muted" title={indicator}>
                  {truncate(indicator, 32)}
                </span>
              ))}
              {artifact.indicators.length > 3 ? (
                <span className="text-[10px] text-muted">+{artifact.indicators.length - 3}</span>
              ) : null}
            </span>
          )}
        </Td>
        <Td className="text-right">
          {artifact.isSuspicious ? <CircleAlert className="ml-auto h-4 w-4 text-status-high" aria-label="Suspicious indicator" /> : null}
        </Td>
      </tr>
      {expanded ? (
        <tr>
          <td colSpan={5} className="border-b border-line/70 bg-surface-2/50 px-4 py-3">
            <p className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-muted">Normalized payload (untrusted data)</p>
            <pre className="max-h-64 overflow-auto whitespace-pre-wrap break-all font-mono text-[11px] text-ink">
              {prettyJson(artifact.dataJson)}
            </pre>
          </td>
        </tr>
      ) : null}
    </>
  )
}
