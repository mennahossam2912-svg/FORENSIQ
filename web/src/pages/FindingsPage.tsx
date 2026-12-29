import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { ListChecks, Microscope, Search } from 'lucide-react'
import { findingsApi } from '../api/findings'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card } from '../components/ui/Card'
import { Dialog } from '../components/ui/Dialog'
import { Select, TextInput } from '../components/ui/Form'
import { EmptyState, ErrorState, InlineNotice, Skeleton } from '../components/ui/Feedback'
import {
  findingSeverityLabels,
  findingSeverityTones,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import { formatDateTime, truncate } from '../lib/format'
import type {
  CaseFinding,
  FindingSeverity,
  VerificationStatus,
} from '../types/api'

const PAGE_SIZE = 20

type PendingAction = { finding: CaseFinding; status: VerificationStatus } | null

export function FindingsPage() {
  const queryClient = useQueryClient()
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [severity, setSeverity] = useState<FindingSeverity | undefined>(undefined)
  const [verification, setVerification] = useState<VerificationStatus | undefined>(undefined)
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [pending, setPending] = useState<PendingAction>(null)
  const [note, setNote] = useState('')

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const findings = useQuery({
    queryKey: [
      'case-findings',
      effectiveCaseId,
      severity,
      verification,
      search,
      page,
    ],
    queryFn: ({ signal }) =>
      findingsApi.listForCase(
        effectiveCaseId!,
        {
          severity,
          verificationStatus: verification,
          search: search.trim() || undefined,
          page,
          pageSize: PAGE_SIZE,
        },
        signal,
      ),
    enabled: effectiveCaseId !== undefined,
  })

  const review = useMutation({
    mutationFn: ({ findingId, status, note }: { findingId: number; status: VerificationStatus; note?: string }) =>
      findingsApi.review(findingId, { verificationStatus: status, note: note?.trim() || null }),
    onSuccess: () => {
      setPending(null)
      setNote('')
      void queryClient.invalidateQueries({ queryKey: ['case-findings', effectiveCaseId] })
      void queryClient.invalidateQueries({ queryKey: ['dashboard'] })
      void queryClient.invalidateQueries({ queryKey: ['analysis-results'] })
      void queryClient.invalidateQueries({ queryKey: ['run-artifacts'] })
    },
  })

  const items = findings.data?.items ?? []
  const totalPages = findings.data ? Math.max(1, Math.ceil(findings.data.totalCount / PAGE_SIZE)) : 1

  const actionLabel =
    pending?.status === 1 ? 'Confirm finding' : pending?.status === 2 ? 'Mark as false positive' : 'Reopen finding'

  return (
    <div>
      <PageHeader
        eyebrow="Review queue"
        title="Findings"
        description="Advisory findings aggregated across all completed analysis runs of the selected case. Confirm, mark as false positive, or reopen — every decision is persisted and audited."
        actions={
          <Link to="/investigations">
            <Button icon={<Microscope className="h-4 w-4" aria-hidden="true" />}>
              Analysis runs
            </Button>
          </Link>
        }
      />

      <InlineNotice tone="accent" title="Advisory findings">
        Findings are analysis output, not verified facts. Your review decisions are stored on the
        finding and shown to the whole case team.
      </InlineNotice>

      <Card className="mt-4">
        <div className="flex flex-wrap items-end gap-3 border-b border-line p-4">
          <CaseSelect
            value={effectiveCaseId}
            onChange={(next) => {
              setCaseId(next)
              setPage(1)
            }}
          />
          <div className="flex items-end gap-2">
            <label className="field-label mb-0" htmlFor="finding-severity">
              Severity
            </label>
            <Select
              id="finding-severity"
              aria-label="Severity filter"
              value={severity?.toString() ?? ''}
              onChange={(event) => {
                setSeverity(event.target.value === '' ? undefined : (Number(event.target.value) as FindingSeverity))
                setPage(1)
              }}
              className="h-10 w-36"
            >
              <option value="">All severities</option>
              {([0, 1, 2, 3] as FindingSeverity[]).map((value) => (
                <option key={value} value={value}>
                  {findingSeverityLabels[value]}
                </option>
              ))}
            </Select>
          </div>
          <div className="flex items-end gap-2">
            <label className="field-label mb-0" htmlFor="finding-status">
              Review status
            </label>
            <Select
              id="finding-status"
              aria-label="Review status filter"
              value={verification?.toString() ?? ''}
              onChange={(event) => {
                setVerification(event.target.value === '' ? undefined : (Number(event.target.value) as VerificationStatus))
                setPage(1)
              }}
              className="h-10 w-44"
            >
              <option value="">All statuses</option>
              {([0, 1, 2] as VerificationStatus[]).map((value) => (
                <option key={value} value={value}>
                  {verificationStatusLabels[value]}
                </option>
              ))}
            </Select>
          </div>
          <label className="relative block w-full sm:w-64">
            <span className="sr-only">Search findings</span>
            <Search className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted" aria-hidden="true" />
            <TextInput
              value={search}
              onChange={(event) => {
                setSearch(event.target.value)
                setPage(1)
              }}
              placeholder="Search title or description…"
              className="pl-9"
              aria-label="Search findings"
            />
          </label>
        </div>

        {findings.isError ? (
          <ErrorState
            title="Could not load findings"
            message={findings.error instanceof Error ? findings.error.message : 'Try again.'}
            onRetry={() => void findings.refetch()}
          />
        ) : findings.isLoading || cases.isLoading ? (
          <div className="space-y-3 p-4">
            {Array.from({ length: 4 }).map((_, index) => (
              <Skeleton key={index} className="h-24 w-full" />
            ))}
          </div>
        ) : effectiveCaseId === undefined ? (
          <EmptyState
            title="No cases in scope"
            description="Findings appear after a case has a completed analysis run."
            icon={<ListChecks className="h-6 w-6" />}
          />
        ) : items.length === 0 ? (
          <EmptyState
            title={findings.data?.totalCount === 0 && !hasActiveFilters(severity, verification, search) ? 'No findings yet' : 'No findings match'}
            description={
              findings.data?.totalCount === 0 && !hasActiveFilters(severity, verification, search)
                ? 'This case has no advisory findings. Run an analysis on uploaded evidence to produce them.'
                : 'Adjust the filters or search text to see more findings.'
            }
            action={
              hasActiveFilters(severity, verification, search) ? (
                <Button
                  size="sm"
                  onClick={() => {
                    setSeverity(undefined)
                    setVerification(undefined)
                    setSearch('')
                    setPage(1)
                  }}
                >
                  Clear filters
                </Button>
              ) : undefined
            }
          />
        ) : (
          <>
            <p className="border-b border-line px-4 py-2 text-[11px] text-muted">
              {findings.data?.totalCount ?? 0} finding{(findings.data?.totalCount ?? 0) === 1 ? '' : 's'} across all runs
              {findings.data && findings.data.totalCount > PAGE_SIZE
                ? ` · page ${page} of ${totalPages}`
                : ''}
            </p>
            <ul className="divide-y divide-line/70">
              {items.map((finding) => (
                <FindingRow
                  key={finding.findingId}
                  finding={finding}
                  busy={review.isPending}
                  onReview={(status) => {
                    setNote('')
                    setPending({ finding, status })
                  }}
                />
              ))}
            </ul>
            {totalPages > 1 ? (
              <div className="flex items-center justify-between border-t border-line px-4 py-3">
                <Button size="sm" variant="ghost" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                  Previous
                </Button>
                <span className="text-xs text-muted">Page {page} of {totalPages}</span>
                <Button size="sm" variant="ghost" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
                  Next
                </Button>
              </div>
            ) : null}
          </>
        )}
      </Card>

      <Dialog
        open={pending !== null}
        onClose={() => {
          setPending(null)
          setNote('')
        }}
        title={actionLabel}
        description={
          pending
            ? `${pending.finding.title} — ${verificationStatusLabels[pending.status].toLowerCase()} will be recorded with your name and timestamp.`
            : undefined
        }
        footer={
          <>
            <Button
              variant="ghost"
              onClick={() => {
                setPending(null)
                setNote('')
              }}
            >
              Cancel
            </Button>
            <Button
              variant="primary"
              loading={review.isPending}
              onClick={() => {
                if (!pending) return
                review.mutate({
                  findingId: pending.finding.findingId,
                  status: pending.status,
                  note,
                })
              }}
            >
              {actionLabel}
            </Button>
          </>
        }
      >
        <label className="field-label" htmlFor="review-note">
          Investigator note <span className="font-normal text-muted">(optional)</span>
        </label>
        <textarea
          id="review-note"
          value={note}
          onChange={(event) => setNote(event.target.value)}
          rows={3}
          maxLength={1000}
          placeholder="Add context for the review decision…"
          className="w-full rounded-md border border-line bg-base px-3 py-2 text-sm text-ink placeholder:text-muted focus:border-accent focus:outline-none"
        />
        {review.isError ? (
          <p className="mt-2 text-xs text-status-critical">
            {review.error instanceof Error ? review.error.message : 'Review failed. Try again.'}
          </p>
        ) : null}
      </Dialog>
    </div>
  )
}

function confidenceLabel(value: number | null): string | null {
  if (value === null) return null
  return value <= 1 ? `${Math.round(value * 100)}%` : `${Math.round(value)}%`
}

function hasActiveFilters(
  severity: FindingSeverity | undefined,
  verification: VerificationStatus | undefined,
  search: string,
): boolean {
  return severity !== undefined || verification !== undefined || search.trim() !== ''
}

function FindingRow({
  finding,
  busy,
  onReview,
}: {
  finding: CaseFinding
  busy: boolean
  onReview: (status: VerificationStatus) => void
}) {
  return (
    <li className="px-4 py-3">
      <div className="flex flex-wrap items-center gap-2">
        <Badge tone={findingSeverityTones[finding.severity]}>{findingSeverityLabels[finding.severity]}</Badge>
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
          <Link
            to={`/analysis-runs/${finding.analysisRunId}`}
            className="font-mono text-[10px] text-accent hover:underline"
          >
            RUN-{finding.analysisRunId}
          </Link>
        ) : null}
        <span className="ml-auto font-mono text-[11px] text-muted">
          risk {finding.riskScore}
          {confidenceLabel(finding.aiConfidence) ? ` · AI conf. ${confidenceLabel(finding.aiConfidence)}` : ''}
        </span>
      </div>
      <p className="mt-1.5 text-sm font-medium text-ink">{finding.title}</p>
      <p className="mt-0.5 text-xs leading-relaxed text-muted">{finding.description}</p>
      <div className="mt-1.5 flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px] text-muted">
        <span>
          Category: <span className="text-ink">{finding.category}</span>
        </span>
        <span>Created {formatDateTime(finding.createdAtUtc)}</span>
        {finding.evidenceReferences.length > 0 ? (
          <span className="font-mono" title={finding.evidenceReferences.join('\n')}>
            refs: {finding.evidenceReferences.slice(0, 3).map((ref) => truncate(ref, 40)).join(', ')}
            {finding.evidenceReferences.length > 3 ? ` +${finding.evidenceReferences.length - 3}` : ''}
          </span>
        ) : null}
      </div>
      {finding.verificationStatus !== 0 ? (
        <p className="mt-1.5 text-[11px] text-muted">
          Reviewed by <span className="font-medium text-ink">{finding.verifiedByName ?? 'unknown'}</span>
          {finding.verifiedAtUtc ? ` on ${formatDateTime(finding.verifiedAtUtc)}` : ''}
          {finding.verificationNote ? ` — “${finding.verificationNote}”` : ''}
        </p>
      ) : null}
      <div className="mt-2 flex flex-wrap gap-2">
        {finding.verificationStatus === 0 ? (
          <>
            <Button size="sm" variant="primary" disabled={busy} onClick={() => onReview(1)}>
              Confirm
            </Button>
            <Button size="sm" variant="ghost" disabled={busy} onClick={() => onReview(2)}>
              False positive
            </Button>
          </>
        ) : (
          <Button size="sm" variant="ghost" disabled={busy} onClick={() => onReview(0)}>
            Reopen for review
          </Button>
        )}
      </div>
    </li>
  )
}
