import type {
  AnalysisResults,
  AnalysisRunStatus,
  AnalysisRunSummary,
  AnalysisStartResponse,
  AnalysisStatus,
  NormalizedArtifact,
  PagedResult,
} from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

export interface AnalysisRunListParams {
  status?: AnalysisRunStatus
  page?: number
  pageSize?: number
}

export interface AnalysisResultsParams {
  artifactType?: number
  search?: string
  page?: number
  pageSize?: number
}

export interface ArtifactListParams {
  artifactType?: number
  suspiciousOnly?: boolean
  search?: string
  page?: number
  pageSize?: number
}

/** Phase 6 analysis pipeline endpoints. All responses are real backend state. */
export const analysisApi = {
  listRuns: (caseId: number, params: AnalysisRunListParams = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<AnalysisRunSummary>>(
      `/cases/${caseId}/analysis-runs${toQuery({ ...params })}`,
      { signal },
    ),

  getStatus: (runId: number, signal?: AbortSignal) =>
    apiRequest<AnalysisStatus>(`/analysis-runs/${runId}`, { signal }),

  getResults: (runId: number, params: AnalysisResultsParams = {}, signal?: AbortSignal) =>
    apiRequest<AnalysisResults>(`/analysis-runs/${runId}/results${toQuery({ ...params })}`, {
      signal,
    }),

  listArtifacts: (runId: number, params: ArtifactListParams = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<NormalizedArtifact>>(
      `/analysis-runs/${runId}/artifacts${toQuery({ ...params })}`,
      { signal },
    ),

  start: (evidenceId: number, note?: string) =>
    apiRequest<AnalysisStartResponse>(`/evidence/${evidenceId}/analysis`, {
      method: 'POST',
      body: { note: note ?? null },
    }),

  cancel: (runId: number) =>
    apiRequest<AnalysisStatus>(`/analysis-runs/${runId}/cancel`, { method: 'POST' }),

  retry: (runId: number) =>
    apiRequest<AnalysisStartResponse>(`/analysis-runs/${runId}/retry`, { method: 'POST' }),
}
