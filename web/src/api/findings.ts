import type { CaseFinding, PagedResult, ReviewFindingInput } from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

export interface CaseFindingListParams {
  verificationStatus?: number
  severity?: number
  analysisRunId?: number
  search?: string
  page?: number
  pageSize?: number
}

/** Real per-case findings with investigator review actions. */
export const findingsApi = {
  listForCase: (caseId: number, params: CaseFindingListParams = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<CaseFinding>>(`/cases/${caseId}/findings${toQuery({ ...params })}`, {
      signal,
    }),

  review: (findingId: number, input: ReviewFindingInput) =>
    apiRequest<CaseFinding>(`/findings/${findingId}/review`, {
      method: 'POST',
      body: input,
    }),
}
