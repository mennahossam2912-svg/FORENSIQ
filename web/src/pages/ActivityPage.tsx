import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { History } from 'lucide-react'
import { casesApi } from '../api/cases'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Card } from '../components/ui/Card'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { Pagination } from '../components/ui/Pagination'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import { auditActionLabel } from '../lib/labels'
import { formatDateTime, summarizeDetails } from '../lib/format'

/**
 * Activity History — append-only audit events. The API exposes history per case
 * (and per workspace for members); there is no cross-case feed yet, so this page
 * is honestly scoped to a single selected case.
 */
export function ActivityPage() {
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [page, setPage] = useState(1)

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const history = useQuery({
    queryKey: ['activity', effectiveCaseId, page],
    queryFn: () => casesApi.history(effectiveCaseId!, { page, pageSize: 25 }),
    enabled: effectiveCaseId !== undefined,
  })

  const items = history.data?.items ?? []

  return (
    <div>
      <PageHeader
        eyebrow="Audit log"
        title="Activity History"
        description="Append-only audit events for the selected case, newest first. History is read-only: events cannot be edited or deleted. A cross-case feed arrives with the activity backend."
      />

      <Card>
        <div className="flex flex-wrap items-end gap-3 border-b border-line p-4">
          <CaseSelect
            value={effectiveCaseId}
            onChange={(next) => {
              setCaseId(next)
              setPage(1)
            }}
          />
        </div>

        {history.isError ? (
          <ErrorState
            title="Could not load activity"
            message={history.error instanceof Error ? history.error.message : 'Try again.'}
            onRetry={() => void history.refetch()}
          />
        ) : (
          <>
            <Table minWidth="min-w-[860px]" label="Case activity history">
              <thead>
                <tr>
                  <Th>When (UTC)</Th>
                  <Th>Action</Th>
                  <Th>Actor</Th>
                  <Th>Details</Th>
                </tr>
              </thead>
              <tbody>
                {history.isLoading || cases.isLoading ? (
                  Array.from({ length: 6 }).map((_, index) => (
                    <tr key={index}>
                      {Array.from({ length: 4 }).map((__, cell) => (
                        <Td key={cell}>
                          <Skeleton className="h-4 w-full max-w-[160px]" />
                        </Td>
                      ))}
                    </tr>
                  ))
                ) : effectiveCaseId === undefined ? (
                  <TableStateRow colSpan={4}>
                    <EmptyState
                      title="No cases in scope"
                      description="Activity history is shown per case. Create or get assigned to a case first."
                      icon={<History className="h-6 w-6" />}
                    />
                  </TableStateRow>
                ) : items.length === 0 ? (
                  <TableStateRow colSpan={4}>
                    <EmptyState
                      title="No activity recorded"
                      description="Actions on this case — edits, assignments, evidence and analysis events — will appear here."
                    />
                  </TableStateRow>
                ) : (
                  items.map((event) => (
                    <tr key={event.id}>
                      <Td className="whitespace-nowrap font-mono text-[11px] text-muted">
                        {formatDateTime(event.createdAtUtc)}
                      </Td>
                      <Td>
                        <span className="font-medium text-ink">{auditActionLabel(event.action)}</span>
                      </Td>
                      <Td className="text-muted">{event.actorName ?? 'System'}</Td>
                      <Td className="max-w-md break-words text-xs text-muted">
                        {summarizeDetails(event.detailsJson) ?? '—'}
                      </Td>
                    </tr>
                  ))
                )}
              </tbody>
            </Table>
            {history.data ? (
              <Pagination
                page={history.data.page}
                totalPages={history.data.totalPages}
                totalCount={history.data.totalCount}
                onPageChange={setPage}
              />
            ) : null}
          </>
        )}
      </Card>
    </div>
  )
}
