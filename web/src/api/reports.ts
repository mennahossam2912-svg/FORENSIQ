import type { PagedResult, ReportDetail, ReportListItem } from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

/** Real per-case report generation backed by immutable Report/ReportVersion snapshots. */
export const reportsApi = {
  listForCase: (caseId: number, params: { page?: number; pageSize?: number } = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<ReportListItem>>(`/cases/${caseId}/reports${toQuery({ ...params })}`, {
      signal,
    }),

  generate: (caseId: number, reportType: number, title?: string) =>
    apiRequest<ReportDetail>(`/cases/${caseId}/reports`, {
      method: 'POST',
      body: { reportType, title: title ?? null },
    }),

  get: (reportId: number, signal?: AbortSignal) =>
    apiRequest<ReportDetail>(`/reports/${reportId}`, { signal }),
}
