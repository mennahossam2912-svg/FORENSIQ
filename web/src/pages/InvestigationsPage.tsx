import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { ArrowRight, Microscope } from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card } from '../components/ui/Card'
import { Select } from '../components/ui/Form'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { Pagination } from '../components/ui/Pagination'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import {
  analysisRunIsActive,
  analysisRunStatusLabels,
  analysisRunStatusTones,
  analysisStageLabels,
} from '../lib/labels'
import { formatDateTime } from '../lib/format'
import type { AnalysisRunStatus } from '../types/api'

const statusFilterOptions: { value: string; label: string }[] = [
  { value: '', label: 'All statuses' },
  { value: '0', label: 'Queued' },
  { value: '1', label: 'Running' },
  { value: '2', label: 'Completed' },
  { value: '3', label: 'Completed with warnings' },
  { value: '4', label: 'Failed' },
  { value: '5', label: 'Cancelled' },
]

export function InvestigationsPage() {
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [status, setStatus] = useState<AnalysisRunStatus | undefined>(undefined)
  const [page, setPage] = useState(1)

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const runs = useQuery({
    queryKey: ['analysis-runs', effectiveCaseId, status, page],
    queryFn: ({ signal }) =>
      analysisApi.listRuns(
        effectiveCaseId!,
        { status, page, pageSize: 20 },
        signal,
      ),
    enabled: effectiveCaseId !== undefined,
    // Poll only while at least one listed run is still in flight.
    refetchInterval: (query) => {
      const items = query.state.data?.items ?? []
      return items.some((item) => analysisRunIsActive(item.status)) ? 5000 : false
    },
  })

  const items = runs.data?.items ?? []

  return (
    <div>
      <PageHeader
        eyebrow="Forensic analysis"
        title="Investigations"
        description="Volatility analysis runs for a case. Status, stage and score values are live backend state; runs in flight refresh automatically."
        actions={
          <Link to="/evidence">
            <Button icon={<Microscope className="h-4 w-4" aria-hidden="true" />}>
              Go to evidence
            </Button>
          </Link>
        }
      />

      <Card>
        <div className="flex flex-wrap items-end justify-between gap-3 border-b border-line p-4">
          <CaseSelect
            value={effectiveCaseId}
            onChange={(next) => {
              setCaseId(next)
              setPage(1)
            }}
          />
          <div className="flex items-end gap-2">
            <label className="field-label mb-0" htmlFor="run-status-filter">
              Status
            </label>
            <Select
              id="run-status-filter"
              aria-label="Filter by status"
              value={status?.toString() ?? ''}
              onChange={(event) => {
                setStatus(event.target.value === '' ? undefined : (Number(event.target.value) as AnalysisRunStatus))
                setPage(1)
              }}
              className="h-10 w-52"
            >
              {statusFilterOptions.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>
          </div>
        </div>

        {runs.isError ? (
          <ErrorState
            title="Could not load analysis runs"
            message={runs.error instanceof Error ? runs.error.message : 'Try again.'}
            onRetry={() => void runs.refetch()}
          />
        ) : (
          <>
            <Table minWidth="min-w-[1080px]" label="Analysis runs">
              <thead>
                <tr>
                  <Th>Run</Th>
                  <Th>Evidence</Th>
                  <Th>Attempt</Th>
                  <Th>Status</Th>
                  <Th>Stage</Th>
                  <Th>Progress</Th>
                  <Th>Scores</Th>
                  <Th>Created</Th>
                  <Th>Completed</Th>
                  <Th aria-label="Open run" />
                </tr>
              </thead>
              <tbody>
                {runs.isLoading || cases.isLoading ? (
                  Array.from({ length: 5 }).map((_, index) => (
                    <tr key={index}>
                      {Array.from({ length: 10 }).map((__, cell) => (
                        <Td key={cell}>
                          <Skeleton className="h-4 w-full max-w-[120px]" />
                        </Td>
                      ))}
                    </tr>
                  ))
                ) : items.length === 0 ? (
                  <TableStateRow colSpan={10}>
                    <EmptyState
                      title={effectiveCaseId === undefined ? 'No cases in scope' : 'No analysis runs yet'}
                      description={
                        effectiveCaseId === undefined
                          ? 'Analysis runs appear inside a case you can access.'
                          : 'Start an analysis from an evidence item to populate this list.'
                      }
                      action={
                        effectiveCaseId !== undefined ? (
                          <Link to={`/evidence?caseId=${effectiveCaseId}`}>
                            <Button size="sm" variant="primary">
                              Open evidence
                            </Button>
                          </Link>
                        ) : undefined
                      }
                      icon={<Microscope className="h-6 w-6" />}
                    />
                  </TableStateRow>
                ) : (
                  items.map((run) => (
                    <tr key={run.analysisRunId}>
                      <Td>
                        <Link
                          to={`/analysis-runs/${run.analysisRunId}`}
                          className="rounded font-mono text-xs text-ink hover:text-accent focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          RUN-{run.analysisRunId}
                        </Link>
                      </Td>
                      <Td>
                        <Link
                          to={`/evidence/${run.evidenceId}`}
                          className="rounded font-mono text-xs text-muted hover:text-accent focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          EVO-{run.evidenceId}
                        </Link>
                      </Td>
                      <Td className="font-mono text-xs text-muted">#{run.attemptNumber}</Td>
                      <Td>
                        <Badge tone={analysisRunStatusTones[run.status]} dot>
                          {analysisRunStatusLabels[run.status]}
                        </Badge>
                      </Td>
                      <Td className="text-xs text-muted">
                        {run.currentStage !== null ? analysisStageLabels[run.currentStage] : '—'}
                      </Td>
                      <Td>
                        <ProgressBar indeterminate={analysisRunIsActive(run.status)} />
                      </Td>
                      <Td className="font-mono text-[11px] text-muted">
                        {run.deterministicScore !== null || run.aiBlendedScore !== null
                          ? `${run.deterministicScore ?? '—'} / ${run.aiBlendedScore ?? '—'}`
                          : '—'}
                      </Td>
                      <Td className="font-mono text-[11px] text-muted">{formatDateTime(run.createdAtUtc)}</Td>
                      <Td className="font-mono text-[11px] text-muted">
                        {run.completedAtUtc ? formatDateTime(run.completedAtUtc) : '—'}
                      </Td>
                      <Td>
                        <Link
                          to={`/analysis-runs/${run.analysisRunId}`}
                          aria-label={`Open run ${run.analysisRunId}`}
                          className="rounded p-1 text-muted hover:text-accent focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          <ArrowRight className="h-4 w-4" aria-hidden="true" />
                        </Link>
                      </Td>
                    </tr>
                  ))
                )}
              </tbody>
            </Table>
            {runs.data ? (
              <Pagination
                page={runs.data.page}
                totalPages={runs.data.totalPages}
                totalCount={runs.data.totalCount}
                onPageChange={setPage}
              />
            ) : null}
          </>
        )}
      </Card>
    </div>
  )
}

/** Indeterminate bar for in-flight runs — the API exposes no fabricated percentage on the list. */
export function ProgressBar({ percent, indeterminate = false }: { percent?: number; indeterminate?: boolean }) {
  return (
    <div
      className="h-1.5 w-28 overflow-hidden rounded bg-surface-2"
      role="progressbar"
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={percent}
      aria-label={indeterminate ? 'Run in progress' : `${percent ?? 0}% complete`}
    >
      {indeterminate ? (
        <div className="h-full w-1/3 animate-pulse rounded bg-accent" />
      ) : (
        <div className="h-full rounded bg-accent" style={{ width: `${Math.min(100, Math.max(0, percent ?? 0))}%` }} />
      )}
    </div>
  )
}
