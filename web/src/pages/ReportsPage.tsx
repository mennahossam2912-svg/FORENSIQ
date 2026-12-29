import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { FileDown, FilePlus2, Printer } from 'lucide-react'
import { reportsApi } from '../api/reports'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Select, TextInput } from '../components/ui/Form'
import { EmptyState, ErrorState, InlineNotice, Skeleton } from '../components/ui/Feedback'
import {
  analysisRunStatusLabels,
  artifactTypeLabels,
  caseStatusLabels,
  evidenceStatusLabels,
  evidenceTypeLabels,
  findingSeverityLabels,
  findingSeverityTones,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import { formatBytes, formatDateTime, truncate } from '../lib/format'
import { cn } from '../lib/cn'
import type { ReportDetail } from '../types/api'

const REPORT_TYPES = [
  { value: 0, label: 'Technical report', hint: 'Full forensic detail: evidence, runs, findings with review status, artifacts and timeline.' },
  { value: 1, label: 'Executive summary', hint: 'Plain-language overview emphasising confirmed findings and risk posture.' },
] as const

export function ReportsPage() {
  const queryClient = useQueryClient()
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [reportType, setReportType] = useState<number>(0)
  const [title, setTitle] = useState('')
  const [selectedReportId, setSelectedReportId] = useState<number | undefined>(undefined)

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const reports = useQuery({
    queryKey: ['case-reports', effectiveCaseId],
    queryFn: ({ signal }) => reportsApi.listForCase(effectiveCaseId!, { pageSize: 50 }, signal),
    enabled: effectiveCaseId !== undefined,
  })

  const items = reports.data?.items ?? []
  const effectiveReportId = selectedReportId ?? items[0]?.reportId

  const detail = useQuery({
    queryKey: ['report-detail', effectiveReportId],
    queryFn: ({ signal }) => reportsApi.get(effectiveReportId!, signal),
    enabled: effectiveReportId !== undefined,
  })

  const generate = useMutation({
    mutationFn: () =>
      reportsApi.generate(effectiveCaseId!, reportType, title.trim() || undefined),
    onSuccess: (created) => {
      setTitle('')
      setSelectedReportId(created.reportId)
      void queryClient.invalidateQueries({ queryKey: ['case-reports', effectiveCaseId] })
    },
  })

  return (
    <div>
      <PageHeader
        eyebrow="Reporting"
        title="Reports"
        description="Generate immutable, versioned reports from real case data — evidence, analysis runs, findings with review decisions, timeline events and notes."
      />

      <div className="grid gap-4 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
        <div className="space-y-4">
          {detail.isError ? (
            <ErrorState
              title="Could not load report"
              message={detail.error instanceof Error ? detail.error.message : 'Try again.'}
              onRetry={() => void detail.refetch()}
            />
          ) : detail.isLoading || (effectiveReportId !== undefined && !detail.data) ? (
            <Card className="report-print">
              <CardBody className="space-y-3 p-6">
                {Array.from({ length: 6 }).map((_, index) => (
                  <Skeleton key={index} className="h-8 w-full" />
                ))}
              </CardBody>
            </Card>
          ) : detail.data ? (
            <ReportPreview report={detail.data} />
          ) : (
            <Card className="report-print">
              <CardBody className="p-0">
                <EmptyState
                  title={effectiveCaseId === undefined ? 'No cases in scope' : 'No reports yet'}
                  description={
                    effectiveCaseId === undefined
                      ? 'Reports are generated per case.'
                      : 'Generate a report on the right to snapshot this case’s evidence, runs, findings and timeline.'
                  }
                  icon={<FileDown className="h-6 w-6" />}
                />
              </CardBody>
            </Card>
          )}
        </div>

        <div className="space-y-4">
          <Card>
            <CardHeader title="Generate report" description="Snapshots the current case state into a stored, versioned report." />
            <CardBody className="space-y-3">
              <CaseSelect
                value={effectiveCaseId}
                onChange={(next) => {
                  setCaseId(next)
                  setSelectedReportId(undefined)
                }}
              />
              <div>
                <label className="field-label" htmlFor="report-type">Report type</label>
                <Select
                  id="report-type"
                  value={reportType.toString()}
                  onChange={(event) => setReportType(Number(event.target.value))}
                  className="h-10 w-full"
                >
                  {REPORT_TYPES.map((option) => (
                    <option key={option.value} value={option.value}>{option.label}</option>
                  ))}
                </Select>
                <p className="mt-1 text-[11px] text-muted">
                  {REPORT_TYPES.find((o) => o.value === reportType)?.hint}
                </p>
              </div>
              <div>
                <label className="field-label" htmlFor="report-title">
                  Title <span className="font-normal text-muted">(optional)</span>
                </label>
                <TextInput
                  id="report-title"
                  value={title}
                  onChange={(event) => setTitle(event.target.value)}
                  placeholder="Defaults to case title + report type"
                  maxLength={200}
                />
              </div>
              <Button
                variant="primary"
                className="w-full"
                icon={<FilePlus2 className="h-4 w-4" aria-hidden="true" />}
                loading={generate.isPending}
                disabled={effectiveCaseId === undefined}
                onClick={() => generate.mutate()}
              >
                Generate report
              </Button>
              {generate.isError ? (
                <InlineNotice tone="critical" title="Generation failed">
                  {generate.error instanceof Error ? generate.error.message : 'Try again.'}
                </InlineNotice>
              ) : null}
            </CardBody>
          </Card>

          <Card>
            <CardHeader title="Saved reports" description="Immutable snapshots — regenerate to capture later review decisions." />
            <CardBody className="p-0">
              {reports.isLoading ? (
                <div className="space-y-2 p-4">
                  {Array.from({ length: 3 }).map((_, index) => (
                    <Skeleton key={index} className="h-12 w-full" />
                  ))}
                </div>
              ) : reports.isError ? (
                <ErrorState
                  title="Could not load reports"
                  message={reports.error instanceof Error ? reports.error.message : 'Try again.'}
                  onRetry={() => void reports.refetch()}
                />
              ) : items.length === 0 ? (
                <p className="px-4 py-6 text-center text-xs text-muted">
                  {effectiveCaseId === undefined ? 'No cases in scope.' : 'No reports generated for this case yet.'}
                </p>
              ) : (
                <ul className="divide-y divide-line/60">
                  {items.map((report) => (
                    <li key={report.reportId}>
                      <button
                        type="button"
                        onClick={() => setSelectedReportId(report.reportId)}
                        aria-pressed={effectiveReportId === report.reportId}
                        className={cn(
                          'flex w-full items-center gap-3 px-4 py-2.5 text-left transition-colors hover:bg-surface-2/70',
                          effectiveReportId === report.reportId && 'bg-accent/10',
                        )}
                      >
                        <div className="min-w-0 flex-1">
                          <p className="truncate text-xs font-semibold text-ink">{report.title}</p>
                          <p className="mt-0.5 text-[10px] text-muted">
                            v{report.latestVersionNumber} · {REPORT_TYPES.find((t) => t.value === report.reportType)?.label ?? 'Report'} · {formatDateTime(report.generatedAtUtc)}
                          </p>
                        </div>
                        <span className="text-[10px] text-muted">{report.generatedByName}</span>
                      </button>
                    </li>
                  ))}
                </ul>
              )}
            </CardBody>
          </Card>

          <InlineNotice tone="accent" title="How reports work">
            Each generation stores an immutable snapshot (versioned, SHA-256 recorded). Confirmed
            findings are distinguished from pending review; unreviewed items are labelled as such.
            “Print / save as PDF” exports the on-screen snapshot via the browser.
          </InlineNotice>
        </div>
      </div>
    </div>
  )
}

function ReportPreview({ report }: { report: ReportDetail }) {
  const snapshot = report.snapshot
  const confirmed = snapshot.findings.filter((f) => f.verificationStatus === 1).length
  const pending = snapshot.findings.filter((f) => f.verificationStatus === 0).length
  const rejected = snapshot.findings.filter((f) => f.verificationStatus === 2).length

  return (
    <Card className="report-print">
      <CardHeader
        title={
          <span className="flex flex-wrap items-center gap-2">
            {report.title}
            <Badge tone="accent">v{report.latestVersionNumber}</Badge>
          </span>
        }
        description={`${snapshot.caseNumber} — ${snapshot.caseTitle} · generated ${formatDateTime(snapshot.generatedAtUtc)} by ${snapshot.generatedByName}`}
        actions={
          <Button
            size="sm"
            variant="secondary"
            icon={<Printer className="h-3.5 w-3.5" aria-hidden="true" />}
            onClick={() => window.print()}
          >
            Print / save as PDF
          </Button>
        }
      />
      <CardBody className="space-y-6">
        <section>
          <h3 className="text-xs font-semibold uppercase tracking-wider text-muted">Case information</h3>
          <dl className="mt-2 grid gap-x-6 gap-y-1.5 text-xs sm:grid-cols-2">
            <div className="flex gap-2">
              <dt className="w-28 shrink-0 text-muted">Case number</dt>
              <dd className="font-mono text-ink">{snapshot.caseNumber}</dd>
            </div>
            <div className="flex gap-2">
              <dt className="w-28 shrink-0 text-muted">Status</dt>
              <dd className="text-ink">{caseStatusLabels[snapshot.caseStatus as keyof typeof caseStatusLabels] ?? snapshot.caseStatus}</dd>
            </div>
            <div className="flex gap-2 sm:col-span-2">
              <dt className="w-28 shrink-0 text-muted">Description</dt>
              <dd className="text-ink">{snapshot.caseDescription || '—'}</dd>
            </div>
          </dl>
        </section>

        <section>
          <h3 className="text-xs font-semibold uppercase tracking-wider text-muted">
            Investigation summary
          </h3>
          <p className="mt-1 text-xs leading-relaxed text-muted">
            {snapshot.evidence.length} evidence item{snapshot.evidence.length === 1 ? '' : 's'} ·{' '}
            {snapshot.runs.length} analysis run{snapshot.runs.length === 1 ? '' : 's'} ·{' '}
            {snapshot.findings.length} finding{snapshot.findings.length === 1 ? '' : 's'} (
            {confirmed} confirmed, {pending} pending review, {rejected} false positive) ·{' '}
            {snapshot.timelineEvents.length} timeline event
            {snapshot.timelineEvents.length === 1 ? '' : 's'} · {snapshot.suspiciousArtifacts.length} suspicious
            artifact{snapshot.suspiciousArtifacts.length === 1 ? '' : 's'}.
          </p>
        </section>

        <ReportSection title={`Evidence inventory (${snapshot.evidence.length})`}>
          {snapshot.evidence.length === 0 ? (
            <EmptySub text="No evidence recorded for this case." />
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-[11px]">
                <thead>
                  <tr className="border-b border-line text-muted">
                    <th className="py-1.5 pr-3 font-medium">File</th>
                    <th className="py-1.5 pr-3 font-medium">Type</th>
                    <th className="py-1.5 pr-3 font-medium">Status</th>
                    <th className="py-1.5 pr-3 font-medium">Size</th>
                    <th className="py-1.5 pr-3 font-medium">SHA-256</th>
                    <th className="py-1.5 font-medium">Uploaded</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line/50">
                  {snapshot.evidence.map((item) => (
                    <tr key={item.id}>
                      <td className="py-1.5 pr-3 font-medium text-ink">{item.fileName}</td>
                      <td className="py-1.5 pr-3 text-muted">{evidenceTypeLabels[item.evidenceType] ?? item.evidenceType}</td>
                      <td className="py-1.5 pr-3 text-muted">{evidenceStatusLabels[item.evidenceStatus] ?? item.evidenceStatus}</td>
                      <td className="py-1.5 pr-3 font-mono text-muted">{formatBytes(item.sizeBytes)}</td>
                      <td className="py-1.5 pr-3 font-mono text-muted">{item.integrityHash ? truncate(item.integrityHash, 16) : '—'}</td>
                      <td className="py-1.5 text-muted">{formatDateTime(item.uploadedAtUtc)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </ReportSection>

        <ReportSection title={`Analysis runs (${snapshot.runs.length})`}>
          {snapshot.runs.length === 0 ? (
            <EmptySub text="No analysis runs recorded for this case." />
          ) : (
            <ul className="space-y-1.5">
              {snapshot.runs.map((run) => (
                <li key={run.id} className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px] text-muted">
                  <span className="font-mono font-semibold text-ink">RUN-{run.id}</span>
                  <span>{run.evidenceFileName}</span>
                  <Badge tone="neutral">{analysisRunStatusLabels[run.status] ?? run.status}</Badge>
                  <span className="font-mono">
                    {run.volatilityToolName}
                    {run.deterministicScore !== null ? ` · score ${run.deterministicScore}` : ''}
                    {run.aiBlendedScore !== null ? ` · blended ${run.aiBlendedScore}` : ''}
                  </span>
                  <span>{formatDateTime(run.createdAtUtc)}</span>
                </li>
              ))}
            </ul>
          )}
        </ReportSection>

        <ReportSection title={`Findings (${snapshot.findings.length})`}>
          {snapshot.findings.length === 0 ? (
            <EmptySub text="No findings recorded for this case." />
          ) : (
            <ul className="space-y-2">
              {snapshot.findings.map((finding) => (
                <li key={finding.id} className="rounded border border-line bg-surface-2/60 px-3 py-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone={findingSeverityTones[finding.severity]}>
                      {findingSeverityLabels[finding.severity]}
                    </Badge>
                    <Badge tone={verificationStatusTones[finding.verificationStatus]}>
                      {verificationStatusLabels[finding.verificationStatus]}
                    </Badge>
                    {finding.attackTechniqueId ? (
                      <span className="font-mono text-[10px] text-muted">
                        {finding.attackTechniqueId}
                        {finding.attackTactic ? ` · ${finding.attackTactic}` : ''}
                      </span>
                    ) : null}
                    {finding.analysisRunId !== null ? (
                      <span className="font-mono text-[10px] text-muted">RUN-{finding.analysisRunId}</span>
                    ) : null}
                  </div>
                  <p className="mt-1 text-xs font-medium text-ink">{finding.title}</p>
                  <p className="mt-0.5 text-[11px] leading-relaxed text-muted">{finding.description}</p>
                  <p className="mt-1 text-[10px] text-muted">
                    {finding.verificationStatus === 1 ? (
                      <>
                        Confirmed by <span className="font-medium text-ink">{finding.verifiedByName ?? 'unknown'}</span>
                        {finding.verifiedAtUtc ? ` on ${formatDateTime(finding.verifiedAtUtc)}` : ''}
                      </>
                    ) : finding.verificationStatus === 2 ? (
                      <>
                        Marked false positive by <span className="font-medium text-ink">{finding.verifiedByName ?? 'unknown'}</span>
                      </>
                    ) : (
                      'Awaiting investigator review — advisory only.'
                    )}
                    {finding.verificationNote ? ` Note: “${finding.verificationNote}”` : ''}
                  </p>
                </li>
              ))}
            </ul>
          )}
        </ReportSection>

        <ReportSection title={`Suspicious artifacts (${snapshot.suspiciousArtifacts.length})`}>
          {snapshot.suspiciousArtifacts.length === 0 ? (
            <EmptySub text="No suspicious artifacts flagged in completed runs." />
          ) : (
            <ul className="space-y-1">
              {snapshot.suspiciousArtifacts.map((artifact) => (
                <li key={artifact.stableId} className="text-[11px] text-muted">
                  <span className="font-mono font-medium text-ink">{artifact.stableId}</span>
                  {' · '}{artifactTypeLabels[artifact.artifactType] ?? artifact.artifactType}
                  {' · '}{artifact.name}
                  {artifact.indicators.length > 0 ? ` — ${artifact.indicators.join(', ')}` : ''}
                </li>
              ))}
            </ul>
          )}
        </ReportSection>

        <ReportSection title={`Timeline events (${snapshot.timelineEvents.length})`}>
          {snapshot.timelineEvents.length === 0 ? (
            <EmptySub text="No timeline events generated for this case." />
          ) : (
            <ul className="space-y-1">
              {snapshot.timelineEvents.slice(0, 30).map((event) => (
                <li key={event.id} className="flex items-start gap-2 text-[11px] text-muted">
                  <span className="w-32 shrink-0 font-mono">{formatDateTime(event.occurredAtUtc)}</span>
                  <span className={cn('min-w-0 flex-1', event.isSuspicious && 'font-medium text-ink')}>
                    {event.title}
                    {event.attackTechniqueId ? ` (${event.attackTechniqueId})` : ''}
                  </span>
                  {event.isSuspicious ? <Badge tone="high">Suspicious</Badge> : null}
                </li>
              ))}
              {snapshot.timelineEvents.length > 30 ? (
                <li className="text-[10px] text-muted">… and {snapshot.timelineEvents.length - 30} more events</li>
              ) : null}
            </ul>
          )}
        </ReportSection>

        <ReportSection title={`Investigator notes (${snapshot.notes.length})`}>
          {snapshot.notes.length === 0 ? (
            <EmptySub text="No notes recorded for this case." />
          ) : (
            <ul className="space-y-2">
              {snapshot.notes.map((note) => (
                <li key={note.id} className="rounded border border-line bg-surface-2/60 px-3 py-2">
                  <p className="text-[10px] text-muted">
                    <span className="font-medium text-ink">{note.authorName}</span> · {formatDateTime(note.createdAtUtc)}
                  </p>
                  <p className="mt-0.5 text-xs leading-relaxed text-ink">{note.content}</p>
                </li>
              ))}
            </ul>
          )}
        </ReportSection>

        <footer className="border-t border-line pt-3 font-mono text-[10px] text-muted">
          {snapshot.caseNumber} · report v{report.latestVersionNumber} · generated{' '}
          {formatDateTime(snapshot.generatedAtUtc)} · immutable snapshot
          {report.versions[0]?.sha256 ? ` · sha256 ${truncate(report.versions[0].sha256, 20)}` : ''}
        </footer>
      </CardBody>
    </Card>
  )
}

function ReportSection({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section>
      <h3 className="text-xs font-semibold uppercase tracking-wider text-muted">{title}</h3>
      <div className="mt-2">{children}</div>
    </section>
  )
}

function EmptySub({ text }: { text: string }) {
  return <p className="text-[11px] italic text-muted">{text}</p>
}
