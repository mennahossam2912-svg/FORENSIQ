import { useState } from 'react'
import type { FormEvent } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router-dom'
import { Filter, Plus, Search, X } from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { casesApi } from '../api/cases'
import { evidenceApi, type EvidenceListParams } from '../api/evidence'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card } from '../components/ui/Card'
import { PageHeader } from '../components/layout/PageHeader'
import { Select, TextInput } from '../components/ui/Form'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { Pagination } from '../components/ui/Pagination'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import { formatBytes, formatDate, truncate } from '../lib/format'
import {
  analysisRunIsActive,
  analysisRunStatusLabels,
  analysisRunStatusTones,
  deletionOutcomeLabels,
  deletionOutcomeTones,
  evidenceTypeLabels,
} from '../lib/labels'
import type { DeletionOutcome, EvidenceStatus, EvidenceType } from '../types/api'
import type { AnalysisRunSummary } from '../types/api'

const statusOptions = [
  { value: '', label: 'All statuses' },
  { value: '0', label: 'Uploading' },
  { value: '1', label: 'Uploading' },
  { value: '2', label: 'Uploaded' },
  { value: '3', label: 'Uploaded' },
  { value: '4', label: 'Failed' },
  { value: '5', label: 'Deleted' },
  { value: '6', label: 'Failed' },
]

const typeOptions = [
  { value: '', label: 'All file types' },
  { value: '0', label: evidenceTypeLabels[0] },
  { value: '1', label: evidenceTypeLabels[1] },
]

function readInt(value: string | null): number | undefined {
  if (!value) {
    return undefined
  }
  const parsed = Number(value)
  return Number.isInteger(parsed) && parsed >= 0 ? parsed : undefined
}

function HashCell({
  hash,
  status,
  verifiedAtUtc,
  outcome,
}: {
  hash: string | null
  status: EvidenceStatus
  verifiedAtUtc: string | null
  outcome: DeletionOutcome
}) {
  if (!hash) {
    return <span className="font-mono text-xs text-muted">Hash pending</span>
  }

  return (
    <div className="space-y-1">
      <div className="font-mono text-[11px] text-ink" title={hash}>
        {truncate(hash, 18)}
      </div>
      <Badge tone={verifiedAtUtc ? 'success' : 'medium'}>
        {verifiedAtUtc ? 'SHA-256 verified' : 'SHA-256 recorded'}
      </Badge>
      {outcome !== 0 ? (
        <div>
          <Badge tone={deletionOutcomeTones[outcome]}>
            {deletionOutcomeLabels[outcome]}
          </Badge>
        </div>
      ) : null}
      {status === 4 || status === 6 ? (
        <div className="text-[10px] text-critical">Integrity check did not pass</div>
      ) : null}
    </div>
  )
}

export function EvidenceListPage() {
  const [params, setParams] = useSearchParams()
  const searchFromUrl = params.get('search') ?? ''
  const [searchDraft, setSearchDraft] = useState(searchFromUrl)
  const [previousSearch, setPreviousSearch] = useState(searchFromUrl)

  if (previousSearch !== searchFromUrl) {
    setPreviousSearch(searchFromUrl)
    setSearchDraft(searchFromUrl)
  }

  const cases = useQuery({
    queryKey: ['evidence', 'case-options'],
    queryFn: ({ signal }) => casesApi.list({ pageSize: 100 }, signal),
  })

  const caseItems = cases.data?.items ?? []
  const selectedCaseId = readInt(params.get('caseId')) ?? caseItems[0]?.id
  const caseNumberById = new Map(caseItems.map((item) => [item.id, item.caseNumber]))

  const query: EvidenceListParams = {
    status: readInt(params.get('status')),
    evidenceType: readInt(params.get('evidenceType')) as EvidenceType | undefined,
    search: params.get('search') || undefined,
    page: readInt(params.get('page')) ?? 1,
    pageSize: 20,
  }

  const evidence = useQuery({
    queryKey: ['evidence', 'list', selectedCaseId, query],
    queryFn: ({ signal }) => evidenceApi.list(selectedCaseId!, query, signal),
    enabled: selectedCaseId !== undefined,
  })

  // Latest analysis run per evidence item in the selected case (real backend data).
  const runs = useQuery({
    queryKey: ['analysis-runs', 'evidence-list', selectedCaseId],
    queryFn: ({ signal }) => analysisApi.listRuns(selectedCaseId!, { pageSize: 100 }, signal),
    enabled: selectedCaseId !== undefined,
    refetchInterval: (q) =>
      (q.state.data?.items ?? []).some((run) => analysisRunIsActive(run.status)) ? 8000 : false,
  })

  const latestRunByEvidence = new Map<number, AnalysisRunSummary>()
  for (const run of runs.data?.items ?? []) {
    const existing = latestRunByEvidence.get(run.evidenceId)
    if (!existing || run.createdAtUtc > existing.createdAtUtc) {
      latestRunByEvidence.set(run.evidenceId, run)
    }
  }

  function update(next: Record<string, string | undefined>) {
    const merged = new URLSearchParams(params)
    for (const [key, value] of Object.entries(next)) {
      if (!value) {
        merged.delete(key)
      } else {
        merged.set(key, value)
      }
    }
    if (!('page' in next)) {
      merged.delete('page')
    }
    setParams(merged)
  }

  function submitSearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    update({ search: searchDraft.trim() || undefined })
  }

  function clearFilters() {
    setSearchDraft('')
    setParams(new URLSearchParams())
  }

  const hasFilters = Boolean(
    params.get('caseId') ||
      params.get('status') ||
      params.get('evidenceType') ||
      params.get('search'),
  )
  const items = evidence.data?.items ?? []

  return (
    <div>
      <PageHeader
        title="Evidence Management"
        description="Manually uploaded memory dumps, server-computed SHA-256 records, and live analysis-run status per item."
        actions={
          <Link to={`/evidence/upload${selectedCaseId ? `?caseId=${selectedCaseId}` : ''}`}>
            <Button variant="primary" icon={<Plus className="h-4 w-4" aria-hidden="true" />}>
              Upload Evidence
            </Button>
          </Link>
        }
      />

      <Card>
        <div className="border-b border-line p-4">
          <form
            onSubmit={submitSearch}
            className="grid gap-3 lg:grid-cols-[minmax(0,1.6fr)_repeat(3,minmax(0,180px))_auto_auto]"
          >
            <label className="relative block">
              <span className="sr-only">Search evidence</span>
              <Search
                className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted"
                aria-hidden="true"
              />
              <TextInput
                value={searchDraft}
                onChange={(event) => setSearchDraft(event.target.value)}
                placeholder="Search by evidence ID, filename, or SHA-256 prefix..."
                className="pl-9"
                aria-label="Search evidence"
              />
            </label>

            <Select
              aria-label="Case"
              value={selectedCaseId?.toString() ?? ''}
              onChange={(event) => update({ caseId: event.target.value || undefined })}
            >
              {caseItems.length === 0 ? <option value="">No cases in scope</option> : null}
              {caseItems.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.caseNumber} · {item.title}
                </option>
              ))}
            </Select>

            <Select
              aria-label="File type"
              value={params.get('evidenceType') ?? ''}
              onChange={(event) => update({ evidenceType: event.target.value || undefined })}
            >
              {typeOptions.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>

            <Select
              aria-label="Status"
              value={params.get('status') ?? ''}
              onChange={(event) => update({ status: event.target.value || undefined })}
            >
              {statusOptions.map((option, index) => (
                <option key={`${option.value}-${index}`} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>

            <Button type="submit" variant="secondary" icon={<Filter className="h-4 w-4" aria-hidden="true" />}>
              Apply
            </Button>
            <Button type="button" variant="ghost" onClick={clearFilters} disabled={!hasFilters && !searchDraft}>
              <X className="h-4 w-4" aria-hidden="true" />
              Clear
            </Button>
          </form>
        </div>

        {cases.isError ? (
          <ErrorState
            title="Could not load cases"
            message={cases.error instanceof Error ? cases.error.message : 'Try again.'}
            onRetry={() => void cases.refetch()}
          />
        ) : selectedCaseId === undefined && !cases.isLoading ? (
          <EmptyState
            title="No cases in scope"
            description="Evidence is always listed inside a case you can access. Create or get assigned to a case first."
          />
        ) : evidence.isError ? (
          <ErrorState
            title="Could not load evidence"
            message={evidence.error instanceof Error ? evidence.error.message : 'Try again.'}
            onRetry={() => void evidence.refetch()}
          />
        ) : (
          <>
            <Table minWidth="min-w-[1180px]" label="Evidence">
              <thead>
                <tr>
                  <Th>Evidence ID</Th>
                  <Th>File Name</Th>
                  <Th>Associated Case</Th>
                  <Th>Type</Th>
                  <Th>Size</Th>
                  <Th>Upload Date</Th>
                  <Th>Hash / Integrity</Th>
                  <Th>Analysis Status</Th>
                  <Th>Actions</Th>
                </tr>
              </thead>
              <tbody>
                {evidence.isLoading || cases.isLoading ? (
                  Array.from({ length: 5 }).map((_, index) => (
                    <tr key={index}>
                      {Array.from({ length: 9 }).map((__, cell) => (
                        <Td key={cell}>
                          <Skeleton className="h-4 w-full max-w-[140px]" />
                        </Td>
                      ))}
                    </tr>
                  ))
                ) : items.length === 0 ? (
                  <TableStateRow colSpan={9}>
                    <EmptyState
                      title={hasFilters ? 'No evidence matches these filters' : 'No evidence in this case'}
                      description={
                        hasFilters
                          ? 'Search is a server-side prefix match on filename and SHA-256. Try a shorter term.'
                          : 'Upload a memory image to begin a manually controlled investigation.'
                      }
                      action={
                        hasFilters ? (
                          <Button size="sm" onClick={clearFilters}>Clear filters</Button>
                        ) : (
                          <Link to={`/evidence/upload?caseId=${selectedCaseId}`}>
                            <Button size="sm" variant="primary">Upload evidence</Button>
                          </Link>
                        )
                      }
                    />
                  </TableStateRow>
                ) : (
                  items.map((item) => (
                    <tr key={item.id}>
                      <Td>
                        <Link
                          to={`/evidence/${item.id}`}
                          className="rounded font-mono text-xs text-ink hover:text-accent focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          EVO-{item.id}
                        </Link>
                      </Td>
                      <Td>
                        <span className="block max-w-[220px] truncate font-mono text-xs text-ink" title={item.fileName}>
                          {item.fileName}
                        </span>
                        <span className="text-[10px] text-muted">by {item.uploadedByName || 'unknown user'}</span>
                      </Td>
                      <Td className="font-mono text-xs text-muted">
                        {caseNumberById.get(item.caseId) ?? `Case #${item.caseId}`}
                      </Td>
                      <Td>{evidenceTypeLabels[item.evidenceType]}</Td>
                      <Td className="font-mono text-xs">{formatBytes(item.sizeBytes)}</Td>
                      <Td className="text-xs text-muted">{formatDate(item.uploadedAtUtc)}</Td>
                      <Td>
                        <HashCell
                          hash={item.integrityHash}
                          status={item.evidenceStatus}
                          verifiedAtUtc={item.verifiedAtUtc}
                          outcome={item.rawDumpDeletionOutcome}
                        />
                      </Td>
                      <Td>
                        {(() => {
                          const run = latestRunByEvidence.get(item.id)
                          if (!run) {
                            return <span className="text-xs text-muted">Not analyzed</span>
                          }
                          return (
                            <Link
                              to={`/analysis-runs/${run.analysisRunId}`}
                              className="rounded focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                            >
                              <Badge tone={analysisRunStatusTones[run.status]}>
                                {analysisRunStatusLabels[run.status]}
                              </Badge>
                              <span className="mt-1 block font-mono text-[10px] text-muted">
                                RUN-{run.analysisRunId}
                              </span>
                            </Link>
                          )
                        })()}
                      </Td>
                      <Td>
                        <Link
                          to={`/evidence/${item.id}`}
                          className="rounded text-xs font-semibold text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          Inspect
                        </Link>
                      </Td>
                    </tr>
                  ))
                )}
              </tbody>
            </Table>
            <Pagination
              page={evidence.data?.page ?? query.page ?? 1}
              totalPages={evidence.data?.totalPages ?? 1}
              totalCount={evidence.data?.totalCount ?? 0}
              onPageChange={(page) => update({ page: String(page) })}
            />
          </>
        )}
      </Card>
    </div>
  )
}
