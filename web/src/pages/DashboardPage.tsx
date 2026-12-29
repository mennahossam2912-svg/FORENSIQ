import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import {
  Activity,
  ArrowRight,
  Briefcase,
  CheckCircle2,
  Clock3,
  FileUp,
  GitBranch,
  HardDrive,
  ListChecks,
  Microscope,
  Plus,
  ShieldAlert,
} from 'lucide-react'
import { casesApi } from '../api/cases'
import { useAuth } from '../auth/AuthProvider'
import { PageHeader } from '../components/layout/PageHeader'
import { Button } from '../components/ui/Button'
import { Badge } from '../components/ui/Badge'
import { Card, CardBody, CardHeader, StatCard } from '../components/ui/Card'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import {
  analysisRunIsActive,
  analysisRunStatusLabels,
  analysisRunStatusTones,
  auditActionLabel,
  casePriorityLabels,
  casePriorityTones,
  caseStatusLabels,
  caseStatusTones,
  dashboardPriorityLabel,
  dashboardStatusLabel,
  evidenceStatusLabels,
  evidenceStatusTones,
  evidenceTypeLabels,
  findingSeverityLabels,
  findingSeverityTones,
  timelineEventTypeLabels,
  timelineEventTypeTones,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import { formatBytes, formatDateTime, formatRelativeTime, formatToday, truncate } from '../lib/format'
import { useChartColors } from '../lib/chartColors'
import { useDashboardAggregates } from '../lib/useDashboardAggregates'
import type { DashboardFinding } from '../lib/useDashboardAggregates'
import { cn } from '../lib/cn'
import type {
  AnalysisRunSummary,
  CaseSummary,
  DashboardSummary,
  EvidenceSummary,
  TimelineEventItem,
} from '../types/api'

const QUICK_ACTIONS = [
  {
    to: '/cases/new',
    title: 'Create case',
    description: 'Open a new investigation workspace.',
    icon: Plus,
  },
  {
    to: '/evidence/upload',
    title: 'Upload evidence',
    description: 'Add a memory image to a case.',
    icon: FileUp,
  },
  {
    to: '/investigations',
    title: 'View investigations',
    description: 'Analysis runs and pipeline status.',
    icon: Microscope,
  },
  {
    to: '/timeline',
    title: 'Open timeline',
    description: 'Chronological case events.',
    icon: GitBranch,
  },
] as const

export function DashboardPage() {
  const { user } = useAuth()
  const colors = useChartColors()
  const dashboard = useQuery({
    queryKey: ['dashboard'],
    queryFn: ({ signal }) => casesApi.dashboard(signal),
  })
  const aggregates = useDashboardAggregates()

  const data = dashboard.data
  const caseItems = aggregates.cases
  const caseById = new Map<number, CaseSummary>(caseItems.map((item) => [item.id, item]))

  const allEvidence = aggregates.aggregates.flatMap((agg) =>
    agg.evidence.map((item) => ({ item, caseId: agg.caseId })),
  )
  const allRuns = aggregates.aggregates.flatMap((agg) =>
    agg.runs.map((run) => ({ run, caseId: agg.caseId })),
  )
  const allFindings = aggregates.aggregates.flatMap((agg) => agg.findings)
  const allEvents = aggregates.aggregates.flatMap((agg) =>
    (agg.timeline?.events ?? []).map((event) => ({ event, caseId: agg.caseId })),
  )

  const evidenceTotalBytes = allEvidence.reduce((sum, entry) => sum + entry.item.sizeBytes, 0)
  const completedCases =
    data?.casesByStatus.find((row) => row.key === 'Closed')?.count ?? 0
  const pendingFindings = allFindings.filter((entry) => entry.finding.verificationStatus === 0).length
  const activeRuns = allRuns.filter((entry) => analysisRunIsActive(entry.run.status)).length

  const loading = dashboard.isLoading || aggregates.isLoading

  return (
    <div>
      <PageHeader
        eyebrow={formatToday()}
        title={user ? `Welcome, ${user.name.split(/\s+/)[0]}` : 'Dashboard'}
        description="A role-scoped overview of your cases, evidence, analysis activity and findings — every figure comes from the live database."
        actions={
          <>
            <Link to="/cases/new">
              <Button variant="primary" icon={<Plus className="h-4 w-4" aria-hidden="true" />}>
                New case
              </Button>
            </Link>
            <Link to="/evidence/upload">
              <Button icon={<FileUp className="h-4 w-4" aria-hidden="true" />}>
                Upload evidence
              </Button>
            </Link>
          </>
        }
      />

      {dashboard.isError ? (
        <Card>
          <ErrorState
            title="Could not load the dashboard"
            message={dashboard.error instanceof Error ? dashboard.error.message : 'Try again.'}
            onRetry={() => void dashboard.refetch()}
          />
        </Card>
      ) : null}

      {/* ── Key metrics ─────────────────────────────────────────── */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-6">
        {loading || !data ? (
          Array.from({ length: 6 }).map((_, index) => (
            <div key={index} className="surface-panel p-4">
              <Skeleton className="h-3 w-20" />
              <Skeleton className="mt-3 h-8 w-16" />
              <Skeleton className="mt-2 h-3 w-28" />
            </div>
          ))
        ) : (
          <>
            <StatCard label="Total cases" value={data.totalCases} hint="All cases you can access" icon={<Briefcase className="h-4 w-4" />} />
            <StatCard label="Active cases" value={data.activeCases} hint="Open, in progress or under review" icon={<Activity className="h-4 w-4" />} />
            <StatCard label="Completed" value={completedCases} hint="Closed cases in your scope" icon={<CheckCircle2 className="h-4 w-4" />} />
            <StatCard
              label="Evidence items"
              value={allEvidence.length}
              hint={allEvidence.length > 0 ? formatBytes(evidenceTotalBytes) : 'Across your cases'}
              icon={<HardDrive className="h-4 w-4" />}
            />
            <StatCard
              label="Analysis runs"
              value={allRuns.length}
              hint={activeRuns > 0 ? `${activeRuns} in flight` : 'Across your cases'}
              icon={<Microscope className="h-4 w-4" />}
            />
            <StatCard
              label="Findings to review"
              value={pendingFindings}
              hint={allFindings.length > 0 ? `${allFindings.length} advisory total` : 'From completed runs'}
              icon={<ListChecks className="h-4 w-4" />}
            />
          </>
        )}
      </div>

      {/* ── Quick actions ───────────────────────────────────────── */}
      <div className="mt-4 grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {QUICK_ACTIONS.map((action) => (
          <Link
            key={action.to}
            to={action.to}
            className="group surface-panel flex items-center gap-3 p-4 transition-colors hover:border-accent/50 hover:bg-surface-2/60 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded border border-line bg-surface-2 text-accent">
              <action.icon className="h-4 w-4" aria-hidden="true" />
            </span>
            <span className="min-w-0 flex-1">
              <span className="block text-sm font-semibold text-ink">{action.title}</span>
              <span className="block truncate text-[11px] text-muted">{action.description}</span>
            </span>
            <ArrowRight className="h-4 w-4 shrink-0 text-muted transition-transform group-hover:translate-x-0.5 group-hover:text-accent" aria-hidden="true" />
          </Link>
        ))}
      </div>

      {/* ── Recent cases + audit activity ───────────────────────── */}
      <div className="mt-4 grid gap-4 xl:grid-cols-[1.2fr_0.8fr]">
        <RecentCasesCard cases={caseItems.slice(0, 8)} loading={aggregates.isLoading} />
        <RecentActivityCard data={data} loading={dashboard.isLoading} colors={colors} />
      </div>

      {/* ── Distributions ───────────────────────────────────────── */}
      <div className="mt-4 grid gap-4 xl:grid-cols-2">
        <Card>
          <CardHeader title="Cases by status" description="Real case counts for your role scope." />
          <CardBody>
            {data ? <StatusBars counts={data.casesByStatus} colors={colors} /> : <Skeleton className="h-52 w-full" />}
          </CardBody>
        </Card>
        <Card>
          <CardHeader title="Cases by priority" description="Priority distribution across accessible cases." />
          <CardBody>
            {data ? <PriorityBars counts={data.casesByPriority} colors={colors} /> : <Skeleton className="h-52 w-full" />}
          </CardBody>
        </Card>
      </div>

      {/* ── Evidence + investigation activity ───────────────────── */}
      <div className="mt-4 grid gap-4 xl:grid-cols-2">
        <EvidenceCard
          entries={allEvidence}
          caseById={caseById}
          totalBytes={evidenceTotalBytes}
          loading={aggregates.isLoading}
        />
        <RunsCard entries={allRuns} caseById={caseById} loading={aggregates.isLoading} />
      </div>

      {/* ── Timeline + findings ─────────────────────────────────── */}
      <div className="mt-4 grid gap-4 xl:grid-cols-2">
        <TimelineCard entries={allEvents} caseById={caseById} loading={aggregates.isLoading} />
        <FindingsCard entries={allFindings} caseById={caseById} loading={aggregates.isLoading} />
      </div>
    </div>
  )
}

function RecentCasesCard({ cases, loading }: { cases: CaseSummary[]; loading: boolean }) {
  return (
    <Card>
      <CardHeader
        title="Recent cases"
        description="Most recently updated cases you are allowed to see."
        actions={
          <Link to="/cases" className="text-xs font-medium text-accent hover:underline">
            View all
          </Link>
        }
      />
      {loading ? (
        <div className="space-y-2 p-4">
          {Array.from({ length: 5 }).map((_, index) => (
            <Skeleton key={index} className="h-10 w-full" />
          ))}
        </div>
      ) : (
        <Table minWidth="min-w-[720px]" label="Recent cases">
          <thead>
            <tr>
              <Th>Case</Th>
              <Th>Investigator</Th>
              <Th>Status</Th>
              <Th>Priority</Th>
              <Th>Updated</Th>
            </tr>
          </thead>
          <tbody>
            {cases.length > 0 ? (
              cases.map((item) => (
                <tr key={item.id}>
                  <Td>
                    <Link
                      to={`/cases/${item.id}`}
                      className="block rounded focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                    >
                      <span className="block font-medium text-ink hover:text-accent">{item.title}</span>
                      <span className="mt-0.5 block font-mono text-[10px] text-muted">{item.caseNumber}</span>
                    </Link>
                  </Td>
                  <Td className="max-w-40 truncate text-muted">
                    {item.assignedInvestigators.length > 0
                      ? item.assignedInvestigators.map((assignee) => assignee.name).join(', ')
                      : item.createdByName}
                  </Td>
                  <Td>
                    <Badge tone={caseStatusTones[item.status]}>{caseStatusLabels[item.status]}</Badge>
                  </Td>
                  <Td>
                    <Badge tone={casePriorityTones[item.priority]}>{casePriorityLabels[item.priority]}</Badge>
                  </Td>
                  <Td className="whitespace-nowrap font-mono text-[11px] text-muted">
                    {formatRelativeTime(item.updatedAtUtc)}
                  </Td>
                </tr>
              ))
            ) : (
              <TableStateRow colSpan={5}>
                <EmptyState
                  title="No cases yet"
                  description="Cases you create or are assigned to will appear here."
                  action={
                    <Link to="/cases/new">
                      <Button size="sm" variant="primary" icon={<Plus className="h-3.5 w-3.5" aria-hidden="true" />}>
                        Create the first case
                      </Button>
                    </Link>
                  }
                />
              </TableStateRow>
            )}
          </tbody>
        </Table>
      )}
    </Card>
  )
}

function RecentActivityCard({
  data,
  loading,
  colors,
}: {
  data: DashboardSummary | undefined
  loading: boolean
  colors: ReturnType<typeof useChartColors>
}) {
  return (
    <Card>
      <CardHeader title="Recent activity" description="Append-only audit events from your scope." />
      <CardBody className="p-0">
        {loading ? (
          <div className="space-y-3 p-4">
            {Array.from({ length: 5 }).map((_, index) => (
              <Skeleton key={index} className="h-10 w-full" />
            ))}
          </div>
        ) : data && data.recentActivity.length > 0 ? (
          <>
            <ul className="divide-y divide-line/70">
              {data.recentActivity.slice(0, 6).map((item) => (
                <li key={item.id} className="flex gap-3 px-4 py-3">
                  <span className="mt-0.5 flex h-7 w-7 shrink-0 items-center justify-center rounded-full border border-line bg-surface-2 text-muted">
                    <Clock3 className="h-3.5 w-3.5" aria-hidden="true" />
                  </span>
                  <div className="min-w-0 flex-1">
                    <p className="text-sm text-ink">
                      <span className="font-medium">{auditActionLabel(item.action)}</span>
                      {item.entityType ? <span className="text-muted"> · {item.entityType}</span> : null}
                    </p>
                    <p className="mt-0.5 text-[11px] text-muted">
                      {item.actorName ?? 'System'} · <span className="font-mono">{formatDateTime(item.createdAtUtc)}</span>
                    </p>
                  </div>
                </li>
              ))}
            </ul>
            {data.activityByDay.length > 0 ? <ActivityByDay days={data.activityByDay} colors={colors} /> : null}
          </>
        ) : (
          <EmptyState
            title="No activity yet"
            description="Audit events will appear after case and workspace actions."
            icon={<Clock3 className="h-6 w-6" />}
          />
        )}
      </CardBody>
    </Card>
  )
}

function ActivityByDay({
  days,
  colors,
}: {
  days: { dateUtc: string; count: number }[]
  colors: ReturnType<typeof useChartColors>
}) {
  const max = Math.max(...days.map((day) => day.count), 1)
  return (
    <div className="border-t border-line px-4 py-3">
      <p className="mb-2 text-[10px] font-semibold uppercase tracking-wider text-muted">
        Audit events — last {days.length} days
      </p>
      <div className="flex h-14 items-end gap-1" role="img" aria-label="Audit activity per day">
        {days.map((day) => (
          <div key={day.dateUtc} className="flex flex-1 flex-col items-center gap-1">
            <div
              className="w-full rounded-sm"
              style={{
                height: `${Math.max((day.count / max) * 100, day.count > 0 ? 8 : 2)}%`,
                minHeight: day.count > 0 ? 4 : 2,
                backgroundColor: day.count > 0 ? colors.accent : colors.line,
                opacity: day.count > 0 ? 0.9 : 0.5,
              }}
              title={`${day.dateUtc.slice(0, 10)}: ${day.count} event(s)`}
            />
            <span className="text-[8px] text-muted">
              {new Date(day.dateUtc).toLocaleDateString(undefined, { weekday: 'narrow' })}
            </span>
          </div>
        ))}
      </div>
    </div>
  )
}

function EvidenceCard({
  entries,
  caseById,
  totalBytes,
  loading,
}: {
  entries: { item: EvidenceSummary; caseId: number }[]
  caseById: Map<number, CaseSummary>
  totalBytes: number
  loading: boolean
}) {
  const recent = [...entries]
    .sort((a, b) => b.item.uploadedAtUtc.localeCompare(a.item.uploadedAtUtc))
    .slice(0, 6)

  return (
    <Card>
      <CardHeader
        title="Evidence overview"
        description={
          entries.length > 0
            ? `${entries.length} item(s) · ${formatBytes(totalBytes)} across your cases`
            : 'Memory images and artifacts attached to your cases.'
        }
        actions={
          <Link to="/evidence" className="text-xs font-medium text-accent hover:underline">
            View all
          </Link>
        }
      />
      <CardBody className="p-0">
        {loading ? (
          <div className="space-y-3 p-4">
            {Array.from({ length: 4 }).map((_, index) => (
              <Skeleton key={index} className="h-10 w-full" />
            ))}
          </div>
        ) : recent.length === 0 ? (
          <EmptyState
            title="No evidence yet"
            description="Upload a memory image to a case to start an analysis."
            icon={<HardDrive className="h-6 w-6" />}
            action={
              <Link to="/evidence/upload">
                <Button size="sm" variant="primary">Upload evidence</Button>
              </Link>
            }
          />
        ) : (
          <ul className="divide-y divide-line/70">
            {recent.map(({ item, caseId }) => (
              <li key={item.id}>
                <Link
                  to={`/evidence/${item.id}`}
                  className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/60 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-accent"
                >
                  <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded border border-line bg-surface-2 text-muted">
                    <HardDrive className="h-3.5 w-3.5" aria-hidden="true" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium text-ink hover:text-accent">
                      {truncate(item.fileName, 42)}
                    </span>
                    <span className="block truncate text-[11px] text-muted">
                      {caseById.get(caseId)?.caseNumber ?? `Case #${caseId}`} ·{' '}
                      {evidenceTypeLabels[item.evidenceType]} · {formatBytes(item.sizeBytes)}
                    </span>
                  </span>
                  <span className="hidden shrink-0 sm:block">
                    <Badge tone={evidenceStatusTones[item.evidenceStatus]}>
                      {evidenceStatusLabels[item.evidenceStatus]}
                    </Badge>
                  </span>
                  <span className="shrink-0 font-mono text-[10px] text-muted">
                    {formatRelativeTime(item.uploadedAtUtc)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      </CardBody>
    </Card>
  )
}

function RunsCard({
  entries,
  caseById,
  loading,
}: {
  entries: { run: AnalysisRunSummary; caseId: number }[]
  caseById: Map<number, CaseSummary>
  loading: boolean
}) {
  const recent = [...entries]
    .sort((a, b) => b.run.createdAtUtc.localeCompare(a.run.createdAtUtc))
    .slice(0, 6)

  return (
    <Card>
      <CardHeader
        title="Investigation activity"
        description="Recent analysis runs across your cases, newest first."
        actions={
          <Link to="/investigations" className="text-xs font-medium text-accent hover:underline">
            View all
          </Link>
        }
      />
      <CardBody className="p-0">
        {loading ? (
          <div className="space-y-3 p-4">
            {Array.from({ length: 4 }).map((_, index) => (
              <Skeleton key={index} className="h-10 w-full" />
            ))}
          </div>
        ) : recent.length === 0 ? (
          <EmptyState
            title="No analysis runs yet"
            description="Runs appear after evidence is analysed with the Volatility pipeline."
            icon={<Microscope className="h-6 w-6" />}
            action={
              <Link to="/investigations">
                <Button size="sm" variant="primary">Open investigations</Button>
              </Link>
            }
          />
        ) : (
          <ul className="divide-y divide-line/70">
            {recent.map(({ run, caseId }) => (
              <li key={run.analysisRunId}>
                <Link
                  to={`/analysis-runs/${run.analysisRunId}`}
                  className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/60 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-accent"
                >
                  <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded border border-line bg-surface-2 text-muted">
                    <Microscope className="h-3.5 w-3.5" aria-hidden="true" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium text-ink hover:text-accent">
                      RUN-{run.analysisRunId} · EVO-{run.evidenceId}
                    </span>
                    <span className="block truncate text-[11px] text-muted">
                      {caseById.get(caseId)?.caseNumber ?? `Case #${caseId}`}
                      {run.aiBlendedScore !== null ? ` · score ${run.aiBlendedScore}` : ''}
                    </span>
                  </span>
                  <Badge tone={analysisRunStatusTones[run.status]}>
                    {analysisRunStatusLabels[run.status]}
                  </Badge>
                  <span className="shrink-0 font-mono text-[10px] text-muted">
                    {formatRelativeTime(run.completedAtUtc ?? run.createdAtUtc)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      </CardBody>
    </Card>
  )
}

function TimelineCard({
  entries,
  caseById,
  loading,
}: {
  entries: { event: TimelineEventItem; caseId: number }[]
  caseById: Map<number, CaseSummary>
  loading: boolean
}) {
  const recent = [...entries]
    .sort((a, b) => b.event.occurredAtUtc.localeCompare(a.event.occurredAtUtc))
    .slice(0, 8)

  return (
    <Card>
      <CardHeader
        title="Timeline overview"
        description="Latest events from generated case timelines."
        actions={
          <Link to="/timeline" className="text-xs font-medium text-accent hover:underline">
            Open timeline
          </Link>
        }
      />
      <CardBody className="p-0">
        {loading ? (
          <div className="space-y-3 p-4">
            {Array.from({ length: 4 }).map((_, index) => (
              <Skeleton key={index} className="h-10 w-full" />
            ))}
          </div>
        ) : recent.length === 0 ? (
          <EmptyState
            title="No timeline events yet"
            description="Timelines are produced by completed analysis runs."
            icon={<Clock3 className="h-6 w-6" />}
            action={
              <Link to="/timeline">
                <Button size="sm" variant="primary">Open timeline</Button>
              </Link>
            }
          />
        ) : (
          <ul className="divide-y divide-line/70">
            {recent.map(({ event, caseId }) => (
              <li key={`${caseId}-${event.id}`}>
                <Link
                  to={`/cases/${caseId}`}
                  className="flex items-center gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/60 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-accent"
                >
                  <span className="w-32 shrink-0 font-mono text-[10px] text-muted">
                    {formatDateTime(event.occurredAtUtc)}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm text-ink">{event.title}</span>
                    <span className="block truncate text-[11px] text-muted">
                      {caseById.get(caseId)?.caseNumber ?? `Case #${caseId}`}
                    </span>
                  </span>
                  <Badge tone={timelineEventTypeTones[event.type]}>
                    {timelineEventTypeLabels[event.type] ?? `Type ${event.type}`}
                  </Badge>
                  {event.isSuspicious ? <Badge tone="critical">Suspicious</Badge> : null}
                </Link>
              </li>
            ))}
          </ul>
        )}
      </CardBody>
    </Card>
  )
}

function FindingsCard({
  entries,
  caseById,
  loading,
}: {
  entries: DashboardFinding[]
  caseById: Map<number, CaseSummary>
  loading: boolean
}) {
  const recent = [...entries]
    .sort((a, b) => (b.completedAtUtc ?? '').localeCompare(a.completedAtUtc ?? ''))
    .slice(0, 6)

  return (
    <Card>
      <CardHeader
        title="Recent findings"
        description="Advisory findings from the latest completed run per case."
        actions={
          <Link to="/findings" className="text-xs font-medium text-accent hover:underline">
            Review queue
          </Link>
        }
      />
      <CardBody className="p-0">
        {loading ? (
          <div className="space-y-3 p-4">
            {Array.from({ length: 4 }).map((_, index) => (
              <Skeleton key={index} className="h-10 w-full" />
            ))}
          </div>
        ) : recent.length === 0 ? (
          <EmptyState
            title="No findings yet"
            description="Advisory findings appear after a completed analysis run."
            icon={<ShieldAlert className="h-6 w-6" />}
            action={
              <Link to="/findings">
                <Button size="sm" variant="primary">Open findings</Button>
              </Link>
            }
          />
        ) : (
          <ul className="divide-y divide-line/70">
            {recent.map((entry) => (
              <li key={`${entry.caseId}-${entry.runId}-${entry.finding.findingId}`}>
                <Link
                  to={`/analysis-runs/${entry.runId}`}
                  className="flex items-start gap-3 px-4 py-2.5 transition-colors hover:bg-surface-2/60 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-accent"
                >
                  <span className="mt-0.5 flex shrink-0 flex-col gap-1">
                    <Badge tone={findingSeverityTones[entry.finding.severity]}>
                      {findingSeverityLabels[entry.finding.severity]}
                    </Badge>
                    <Badge tone={verificationStatusTones[entry.finding.verificationStatus]}>
                      {verificationStatusLabels[entry.finding.verificationStatus]}
                    </Badge>
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-medium text-ink">{entry.finding.title}</span>
                    <span className="block truncate text-[11px] text-muted">
                      {caseById.get(entry.caseId)?.caseNumber ?? `Case #${entry.caseId}`} · RUN-{entry.runId}
                      {entry.finding.attackTechniqueId ? ` · ${entry.finding.attackTechniqueId}` : ''}
                    </span>
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        )}
        {recent.length > 0 ? (
          <p className="border-t border-line px-4 py-2 text-[10px] text-muted">
            Findings are advisory until an investigator reviews them.
          </p>
        ) : null}
      </CardBody>
    </Card>
  )
}

function StatusBars({
  counts,
  colors,
}: {
  counts: { key: string; count: number }[]
  colors: ReturnType<typeof useChartColors>
}) {
  const total = counts.reduce((sum, item) => sum + item.count, 0)
  const toneFor: Record<string, string> = {
    Open: colors.accent,
    InProgress: colors.medium,
    UnderReview: colors.high,
    Closed: colors.success,
    Archived: colors.muted,
  }

  return (
    <div className="space-y-3">
      {counts.map((item) => {
        const label = dashboardStatusLabel(item.key)
        const width = total === 0 ? 0 : (item.count / total) * 100
        return (
          <div key={item.key} className="grid grid-cols-[120px_1fr_40px] items-center gap-3">
            <span className="truncate text-xs text-muted">{label}</span>
            <div className="h-2 rounded bg-surface-2" aria-hidden="true">
              <div
                className="h-2 rounded"
                style={{ width: `${width}%`, backgroundColor: toneFor[item.key] ?? colors.muted }}
              />
            </div>
            <span className="text-right font-mono text-xs text-ink">{item.count}</span>
          </div>
        )
      })}
      <p className="pt-1 text-[11px] text-muted">Total: <span className="font-mono text-ink">{total}</span></p>
    </div>
  )
}

function PriorityBars({
  counts,
  colors,
}: {
  counts: { key: string; count: number }[]
  colors: ReturnType<typeof useChartColors>
}) {
  const total = counts.reduce((sum, item) => sum + item.count, 0)
  const toneFor: Record<string, string> = {
    Low: colors.low,
    Medium: colors.medium,
    High: colors.high,
    Critical: colors.critical,
  }

  return (
    <div className="space-y-3">
      {counts.map((item) => {
        const label = dashboardPriorityLabel(item.key)
        const width = total === 0 ? 0 : (item.count / total) * 100
        return (
          <div key={item.key} className="grid grid-cols-[100px_1fr_40px] items-center gap-3">
            <span className="truncate text-xs text-muted">{label}</span>
            <div className="h-2 rounded bg-surface-2" aria-hidden="true">
              <div className="h-2 rounded" style={{ width: `${width}%`, backgroundColor: toneFor[item.key] ?? colors.muted }} />
            </div>
            <span className="text-right font-mono text-xs text-ink">{item.count}</span>
          </div>
        )
      })}
      <p className="pt-1 text-[11px] text-muted">
        Use priority to triage review order. <span className={cn('font-mono', total === 0 && 'text-muted')}>({total} total)</span>
      </p>
    </div>
  )
}
