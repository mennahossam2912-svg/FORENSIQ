import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { Clock3, ShieldAlert } from 'lucide-react'
import { casesApi } from '../api/cases'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody } from '../components/ui/Card'
import { Select } from '../components/ui/Form'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { timelineEventTypeLabels, timelineEventTypeTones } from '../lib/labels'
import { formatDateTime } from '../lib/format'
import { cn } from '../lib/cn'
import type { TimelineEventItem } from '../types/api'

/**
 * Incident Timeline — reads the real generated timeline for the selected case.
 * Timelines are produced by the analysis pipeline; cases without a completed
 * investigation show an honest empty state rather than sample events.
 */
export function TimelinePage() {
  const navigate = useNavigate()
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [typeFilter, setTypeFilter] = useState<number | 'all'>('all')
  const [suspiciousOnly, setSuspiciousOnly] = useState(false)
  const [order, setOrder] = useState<'desc' | 'asc'>('desc')

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const timeline = useQuery({
    queryKey: ['timeline', effectiveCaseId],
    queryFn: ({ signal }) => casesApi.timeline(effectiveCaseId!, signal),
    enabled: effectiveCaseId !== undefined,
  })

  const typeOptions = useMemo(() => {
    const present = new Set((timeline.data?.events ?? []).map((event) => event.type))
    return Array.from(present).sort((a, b) => a - b)
  }, [timeline.data])

  const events = useMemo(() => {
    const filtered = (timeline.data?.events ?? []).filter(
      (event) =>
        (typeFilter === 'all' || event.type === typeFilter) &&
        (!suspiciousOnly || event.isSuspicious),
    )
    return [...filtered].sort((a, b) => {
      const diff = new Date(a.occurredAtUtc).getTime() - new Date(b.occurredAtUtc).getTime()
      return order === 'asc' ? diff : -diff
    })
  }, [timeline.data, typeFilter, suspiciousOnly, order])

  const hasTimeline = (timeline.data?.events.length ?? 0) > 0

  return (
    <div>
      <PageHeader
        eyebrow="Investigation"
        title="Incident Timeline"
        description="Chronological events reconstructed from the selected case's analysis results: logons, process starts, commands, connections and file activity."
      />

      <Card>
        <div className="flex flex-wrap items-end gap-3 border-b border-line p-4">
          <CaseSelect
            value={effectiveCaseId}
            onChange={(next) => {
              setCaseId(next)
              setTypeFilter('all')
              setSuspiciousOnly(false)
            }}
          />
          <Select
            aria-label="Event type"
            value={typeFilter}
            onChange={(event) =>
              setTypeFilter(event.target.value === 'all' ? 'all' : Number(event.target.value))
            }
            className="h-10 w-52"
            disabled={!hasTimeline}
          >
            <option value="all">All event types</option>
            {typeOptions.map((type) => (
              <option key={type} value={type}>
                {timelineEventTypeLabels[type] ?? `Type ${type}`}
              </option>
            ))}
          </Select>
          <Select
            aria-label="Sort order"
            value={order}
            onChange={(event) => setOrder(event.target.value as 'desc' | 'asc')}
            className="h-10 w-44"
          >
            <option value="desc">Newest first</option>
            <option value="asc">Oldest first</option>
          </Select>
          <label className="flex h-10 cursor-pointer items-center gap-2 text-xs font-medium text-ink">
            <input
              type="checkbox"
              checked={suspiciousOnly}
              onChange={(event) => setSuspiciousOnly(event.target.checked)}
              className="h-4 w-4 accent-[rgb(var(--accent))]"
            />
            Suspicious only
          </label>
          <span className="ml-auto font-mono text-[11px] text-muted">{events.length} events</span>
        </div>

        {timeline.isError ? (
          <ErrorState
            title="Could not load the timeline"
            message={timeline.error instanceof Error ? timeline.error.message : 'Try again.'}
            onRetry={() => void timeline.refetch()}
          />
        ) : timeline.isLoading || cases.isLoading ? (
          <div className="space-y-4 p-6">
            {Array.from({ length: 6 }).map((_, index) => (
              <Skeleton key={index} className="h-14 w-full" />
            ))}
          </div>
        ) : effectiveCaseId === undefined ? (
          <EmptyState
            title="No cases in scope"
            description="The incident timeline is shown per case. Create or get assigned to a case first."
            icon={<Clock3 className="h-6 w-6" />}
          />
        ) : !hasTimeline ? (
          <EmptyState
            title="No timeline generated yet"
            description="This case has no investigation timeline. Timelines are produced by a completed analysis run — start an analysis on its evidence, then return here."
            icon={<Clock3 className="h-6 w-6" />}
            action={
              <Button
                size="sm"
                variant="secondary"
                onClick={() => navigate(`/cases/${effectiveCaseId}`)}
              >
                Open case
              </Button>
            }
          />
        ) : events.length === 0 ? (
          <EmptyState
            title="No events match"
            description="Choose a different event type or clear the suspicious-only filter."
            icon={<Clock3 className="h-6 w-6" />}
          />
        ) : (
          <CardBody>
            <ol className="relative ml-3 space-y-5 border-l border-line pl-6">
              {events.map((event) => (
                <TimelineRow key={event.id} event={event} />
              ))}
            </ol>
            {timeline.data?.generatedAtUtc ? (
              <p className="mt-6 border-t border-line pt-3 font-mono text-[11px] text-muted">
                Timeline v{timeline.data.version ?? '—'} · generated{' '}
                {formatDateTime(timeline.data.generatedAtUtc)}
                {timeline.data.timelineId !== null ? ` · id ${timeline.data.timelineId}` : ''}
              </p>
            ) : null}
          </CardBody>
        )}
      </Card>
    </div>
  )
}

function TimelineRow({ event }: { event: TimelineEventItem }) {
  return (
    <li className="relative">
      <span
        aria-hidden="true"
        className={cn(
          'absolute -left-[31px] top-1 h-3 w-3 rounded-full border-2 border-surface',
          event.isSuspicious ? 'bg-status-critical' : 'bg-accent',
        )}
      />
      <div className="flex flex-wrap items-center gap-2">
        <Badge tone={timelineEventTypeTones[event.type] ?? 'neutral'}>
          {timelineEventTypeLabels[event.type] ?? `Type ${event.type}`}
        </Badge>
        {event.isSuspicious ? (
          <Badge tone="critical" dot>
            Suspicious
          </Badge>
        ) : null}
        {event.attackTechniqueId ? (
          <Badge tone="high">{event.attackTechniqueId}</Badge>
        ) : null}
        <span className="ml-auto font-mono text-[11px] text-muted">
          {formatDateTime(event.occurredAtUtc)}
        </span>
      </div>
      <p className="mt-1 flex items-center gap-1.5 text-sm font-medium text-ink">
        {event.isSuspicious ? (
          <ShieldAlert className="h-3.5 w-3.5 shrink-0 text-status-critical" aria-hidden="true" />
        ) : null}
        {event.title}
      </p>
      <p className="mt-0.5 text-xs leading-relaxed text-muted">{event.description}</p>
      {event.evidenceReference ? (
        <p className="mt-0.5 font-mono text-[10px] text-muted/80">ref: {event.evidenceReference}</p>
      ) : null}
    </li>
  )
}
