import { useQuery } from '@tanstack/react-query'
import { analysisApi } from '../api/analysis'
import { casesApi } from '../api/cases'
import { evidenceApi } from '../api/evidence'
import { analysisRunHasResults } from './labels'
import type {
  AdvisoryFinding,
  AnalysisRunSummary,
  CaseSummary,
  CaseTimeline,
  EvidenceSummary,
} from '../types/api'

/** Cap on how many of the user's most recently updated cases are aggregated. */
const MAX_AGGREGATED_CASES = 15

export interface DashboardFinding {
  finding: AdvisoryFinding
  runId: number
  caseId: number
  completedAtUtc: string | null
}

export interface CaseAggregate {
  caseId: number
  evidence: EvidenceSummary[]
  runs: AnalysisRunSummary[]
  timeline: CaseTimeline | null
  findings: DashboardFinding[]
}

export interface DashboardAggregates {
  cases: CaseSummary[]
  aggregates: CaseAggregate[]
  /** True while the per-case fan-out is still running. */
  isLoading: boolean
  /** True when at least one case failed to aggregate; partial data is still returned. */
  hasPartialErrors: boolean
}

/**
 * Dashboard-wide aggregates built from the real per-case endpoints. There is no
 * global evidence/run/timeline/findings endpoint, so the dashboard fans out over
 * the caller's most recently updated accessible cases (bounded) and merges the
 * results. Every section therefore shows real backend data or an honest empty
 * state — never fabricated totals.
 */
export function useDashboardAggregates(enabled = true): DashboardAggregates {
  const casesQuery = useQuery({
    queryKey: ['dashboard-cases'],
    queryFn: ({ signal }) =>
      casesApi.list({ pageSize: 100, sort: 'updated', direction: 'desc' }, signal),
    enabled,
  })

  const cases = casesQuery.data?.items ?? []
  const aggregateCases = cases.slice(0, MAX_AGGREGATED_CASES)
  const caseKey = aggregateCases.map((item) => item.id).join(',')

  const aggregatesQuery = useQuery({
    queryKey: ['dashboard-aggregates', caseKey],
    enabled: enabled && aggregateCases.length > 0,
    staleTime: 60_000,
    queryFn: async ({ signal }): Promise<{ aggregates: CaseAggregate[]; partialErrors: boolean }> => {
      const settled = await Promise.all(
        aggregateCases.map(async (caseItem): Promise<CaseAggregate | null> => {
          const [evidence, runs, timeline] = await Promise.allSettled([
            evidenceApi.list(caseItem.id, { pageSize: 100 }, signal),
            analysisApi.listRuns(caseItem.id, { pageSize: 50 }, signal),
            casesApi.timeline(caseItem.id, signal),
          ])

          const evidenceItems =
            evidence.status === 'fulfilled' ? evidence.value.items : []
          const runItems = runs.status === 'fulfilled' ? runs.value.items : []
          const timelineValue = timeline.status === 'fulfilled' ? timeline.value : null

          // Findings come from the most recent completed run only — pageSize 1 keeps
          // the artifact payload minimal while findings are returned in full.
          const latestCompleted = runItems
            .filter((run) => analysisRunHasResults(run.status))
            .sort((a, b) => (b.completedAtUtc ?? b.createdAtUtc).localeCompare(a.completedAtUtc ?? a.createdAtUtc))[0]

          let findings: DashboardFinding[] = []
          if (latestCompleted) {
            try {
              const results = await analysisApi.getResults(latestCompleted.analysisRunId, { pageSize: 1 }, signal)
              findings = results.findings.map((finding) => ({
                finding,
                runId: latestCompleted.analysisRunId,
                caseId: caseItem.id,
                completedAtUtc: latestCompleted.completedAtUtc,
              }))
            } catch {
              // A failed results fetch must not sink the whole aggregate.
            }
          }

          const allFailed =
            evidence.status === 'rejected' && runs.status === 'rejected' && timeline.status === 'rejected'
          if (allFailed) {
            return null
          }

          return {
            caseId: caseItem.id,
            evidence: evidenceItems,
            runs: runItems,
            timeline: timelineValue,
            findings,
          }
        }),
      )

      const aggregates = settled.filter((item): item is CaseAggregate => item !== null)
      return { aggregates, partialErrors: aggregates.length < aggregateCases.length }
    },
  })

  return {
    cases,
    aggregates: aggregatesQuery.data?.aggregates ?? [],
    isLoading: casesQuery.isLoading || (aggregateCases.length > 0 && aggregatesQuery.isLoading),
    hasPartialErrors: aggregatesQuery.data?.partialErrors ?? false,
  }
}
