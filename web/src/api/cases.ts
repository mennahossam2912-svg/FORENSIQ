import type {
  CaseDetail,
  CaseHistoryItem,
  CaseSummary,
  CaseTimeline,
  CreateCaseInput,
  DashboardSummary,
  PagedResult,
  UpdateCaseInput,
} from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

export interface CaseListParams {
  workspaceId?: number
  search?: string
  status?: number
  priority?: number
  investigatorId?: number
  createdFromUtc?: string
  createdToUtc?: string
  sort?: string
  direction?: string
  page?: number
  pageSize?: number
}

export const casesApi = {
  list: (params: CaseListParams, signal?: AbortSignal) =>
    apiRequest<PagedResult<CaseSummary>>(`/cases${toQuery({ ...params })}`, { signal }),

  get: (caseId: number, signal?: AbortSignal) =>
    apiRequest<CaseDetail>(`/cases/${caseId}`, { signal }),

  create: (input: CreateCaseInput) =>
    apiRequest<CaseDetail>('/cases', { method: 'POST', body: input }),

  update: (caseId: number, input: UpdateCaseInput) =>
    apiRequest<CaseDetail>(`/cases/${caseId}`, { method: 'PUT', body: input }),

  changeStatus: (caseId: number, status: number, rowVersion: string) =>
    apiRequest<CaseDetail>(`/cases/${caseId}/status`, {
      method: 'PATCH',
      body: { status, rowVersion },
    }),

  remove: (caseId: number) =>
    apiRequest<void>(`/cases/${caseId}`, { method: 'DELETE' }),

  assign: (caseId: number, investigatorId: number) =>
    apiRequest<{ userId: number; name: string; assignedAtUtc: string }>(
      `/cases/${caseId}/assignments`,
      { method: 'POST', body: { investigatorId } },
    ),

  unassign: (caseId: number, investigatorId: number) =>
    apiRequest<void>(`/cases/${caseId}/assignments/${investigatorId}`, {
      method: 'DELETE',
    }),

  history: (caseId: number, params: { page?: number; pageSize?: number; action?: number } = {}) =>
    apiRequest<PagedResult<CaseHistoryItem>>(`/cases/${caseId}/history${toQuery({ ...params })}`),

  timeline: (caseId: number, signal?: AbortSignal) =>
    apiRequest<CaseTimeline>(`/cases/${caseId}/timeline`, { signal }),

  dashboard: (signal?: AbortSignal) =>
    apiRequest<DashboardSummary>('/dashboard/summary', { signal }),
}
