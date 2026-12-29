import { useState } from 'react'
import type { FormEvent } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router-dom'
import { Filter, Plus, Search, X } from 'lucide-react'
import { casesApi, type CaseListParams } from '../api/cases'
import { workspacesApi } from '../api/workspaces'
import { ApiError } from '../lib/http'
import { PageHeader } from '../components/layout/PageHeader'
import { Button } from '../components/ui/Button'
import { Badge } from '../components/ui/Badge'
import { Card } from '../components/ui/Card'
import { Select, TextInput } from '../components/ui/Form'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { Pagination } from '../components/ui/Pagination'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import { casePriorityLabels, casePriorityTones, caseStatusLabels, caseStatusTones } from '../lib/labels'
import { formatDate } from '../lib/format'

const statusOptions = [
  { value: '', label: 'All statuses' },
  { value: '0', label: caseStatusLabels[0] },
  { value: '1', label: caseStatusLabels[1] },
  { value: '2', label: caseStatusLabels[2] },
  { value: '3', label: caseStatusLabels[3] },
  { value: '4', label: caseStatusLabels[4] },
]

const priorityOptions = [
  { value: '', label: 'All priorities' },
  { value: '0', label: casePriorityLabels[0] },
  { value: '1', label: casePriorityLabels[1] },
  { value: '2', label: casePriorityLabels[2] },
  { value: '3', label: casePriorityLabels[3] },
]

function readInt(value: string | null): number | undefined {
  if (!value) return undefined
  const parsed = Number(value)
  return Number.isInteger(parsed) ? parsed : undefined
}

export function CasesPage() {
  const [params, setParams] = useSearchParams()
  const searchFromUrl = params.get('search') ?? ''
  const [searchDraft, setSearchDraft] = useState(searchFromUrl)
  const [prevSearch, setPrevSearch] = useState(searchFromUrl)
  if (prevSearch !== searchFromUrl) {
    setPrevSearch(searchFromUrl)
    setSearchDraft(searchFromUrl)
  }

  const query: CaseListParams = {
    workspaceId: readInt(params.get('workspaceId')),
    search: params.get('search') ?? undefined,
    status: readInt(params.get('status')),
    priority: readInt(params.get('priority')),
    page: readInt(params.get('page')) ?? 1,
    pageSize: 20,
    sort: 'updated',
    direction: 'desc',
  }

  const cases = useQuery({
    queryKey: ['cases', query],
    queryFn: ({ signal }) => casesApi.list(query, signal),
  })

  const workspaces = useQuery({
    queryKey: ['workspaces'],
    queryFn: () => workspacesApi.list(),
  })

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
    query.workspaceId !== undefined ||
      query.search ||
      query.status !== undefined ||
      query.priority !== undefined,
  )

  const items = cases.data?.items ?? []
  const isNotFoundScope = cases.error instanceof ApiError && cases.error.status === 404

  return (
    <div>
      <PageHeader
        title="Cases"
        description="Role-scoped case list. Supervisors see cases in their workspaces; investigators see only cases assigned to them."
        actions={
          <Link to="/cases/new">
            <Button variant="primary" icon={<Plus className="h-4 w-4" aria-hidden="true" />}>
              New case
            </Button>
          </Link>
        }
      />

      <Card>
        <div className="border-b border-line p-4">
          <form onSubmit={submitSearch} className="grid gap-3 lg:grid-cols-[minmax(0,1.4fr)_repeat(3,minmax(0,180px))_auto_auto]">
            <label className="relative block">
              <span className="sr-only">Search cases</span>
              <Search className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted" aria-hidden="true" />
              <TextInput
                value={searchDraft}
                onChange={(event) => setSearchDraft(event.target.value)}
                placeholder="Search title, case number, referenceâ€¦"
                className="pl-9"
                aria-label="Search cases"
              />
            </label>

            <Select
              aria-label="Workspace"
              value={query.workspaceId?.toString() ?? ''}
              onChange={(event) => update({ workspaceId: event.target.value || undefined })}
            >
              <option value="">All workspaces</option>
              {(workspaces.data?.items ?? []).map((workspace) => (
                <option key={workspace.id} value={workspace.id}>
                  {workspace.name}
                </option>
              ))}
            </Select>

            <Select
              aria-label="Status"
              value={query.status?.toString() ?? ''}
              onChange={(event) => update({ status: event.target.value || undefined })}
            >
              {statusOptions.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>

            <Select
              aria-label="Priority"
              value={query.priority?.toString() ?? ''}
              onChange={(event) => update({ priority: event.target.value || undefined })}
            >
              {priorityOptions.map((option) => (
                <option key={option.value} value={option.value}>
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

        {cases.isError && !isNotFoundScope ? (
          <ErrorState
            title="Could not load cases"
            message={cases.error instanceof Error ? cases.error.message : 'Try again.'}
            onRetry={() => void cases.refetch()}
          />
        ) : (
          <>
            <Table minWidth="min-w-[980px]" label="Cases">
              <thead>
                <tr>
                  <Th>Case</Th>
                  <Th>Workspace</Th>
                  <Th>Priority</Th>
                  <Th>Status</Th>
                  <Th>Assignees</Th>
                  <Th>Created</Th>
                  <Th>Updated</Th>
                </tr>
              </thead>
              <tbody>
                {cases.isLoading ? (
                  Array.from({ length: 6 }).map((_, index) => (
                    <tr key={index}>
                      {Array.from({ length: 7 }).map((__, cell) => (
                        <Td key={cell}>
                          <Skeleton className="h-4 w-full max-w-[140px]" />
                        </Td>
                      ))}
                    </tr>
                  ))
                ) : isNotFoundScope ? (
                  <TableStateRow colSpan={7}>
                    <EmptyState
                      title="Workspace not found"
                      description="The selected workspace is not in your scope. Clear the filter to return to your cases."
                      action={<Button size="sm" onClick={clearFilters}>Clear filters</Button>}
                    />
                  </TableStateRow>
                ) : items.length === 0 ? (
                  <TableStateRow colSpan={7}>
                    <EmptyState
                      title={hasFilters ? 'No cases match these filters' : 'No cases yet'}
                      description={
                        hasFilters
                          ? 'Try a different search term or clear the filters.'
                          : 'Supervisors can create a case. Investigators will see cases after they are assigned.'
                      }
                      action={
                        hasFilters ? (
                          <Button size="sm" onClick={clearFilters}>Clear filters</Button>
                        ) : (
                          <Link to="/cases/new">
                            <Button size="sm" variant="primary" icon={<Plus className="h-3.5 w-3.5" aria-hidden="true" />}>
                              Create case
                            </Button>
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
                          to={`/cases/${item.id}`}
                          className="block rounded focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          <span className="block font-medium text-ink hover:text-accent">{item.title}</span>
                          <span className="mt-0.5 block font-mono text-[10px] text-muted">
                            {item.caseNumber}
                            {item.referenceNumber ? ` آ· ${item.referenceNumber}` : ''}
                          </span>
                        </Link>
                      </Td>
                      <Td className="text-muted">{item.workspaceName}</Td>
                      <Td>
                        <Badge tone={casePriorityTones[item.priority]}>{casePriorityLabels[item.priority]}</Badge>
                      </Td>
                      <Td>
                        <Badge tone={caseStatusTones[item.status]}>{caseStatusLabels[item.status]}</Badge>
                      </Td>
                      <Td className="text-muted">
                        {item.assignedInvestigators.length === 0
                          ? 'â€”'
                          : item.assignedInvestigators.map((assignee) => assignee.name).join(', ')}
                      </Td>
                      <Td className="font-mono text-[11px] text-muted">{formatDate(item.createdAtUtc)}</Td>
                      <Td className="font-mono text-[11px] text-muted">{formatDate(item.updatedAtUtc)}</Td>
                    </tr>
                  ))
                )}
              </tbody>
            </Table>

            {cases.data ? (
              <Pagination
                page={cases.data.page}
                totalPages={cases.data.totalPages}
                totalCount={cases.data.totalCount}
                onPageChange={(page) => update({ page: String(page) })}
              />
            ) : null}
          </>
        )}
      </Card>
    </div>
  )
}

