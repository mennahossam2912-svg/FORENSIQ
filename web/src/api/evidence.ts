import type {
  EvidenceCustodyEntry,
  EvidenceDetail,
  EvidenceSummary,
  EvidenceType,
  PagedResult,
  RawDumpDeletionResult,
  StartUploadInput,
  UploadComplete,
  UploadSession,
  UploadStart,
} from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

export interface EvidenceListParams {
  status?: number
  evidenceType?: EvidenceType
  search?: string
  includeDeleted?: boolean
  page?: number
  pageSize?: number
}

export interface CustodyListParams {
  page?: number
  pageSize?: number
}

/** All evidence reads and writes go through the real case/object-scoped Phase 5 API. */
export const evidenceApi = {
  list: (caseId: number, params: EvidenceListParams = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<EvidenceSummary>>(
      `/cases/${caseId}/evidence${toQuery({ ...params })}`,
      { signal },
    ),

  startUpload: (caseId: number, input: StartUploadInput) =>
    apiRequest<UploadStart>(`/cases/${caseId}/evidence/uploads`, {
      method: 'POST',
      body: input,
    }),

  getSession: (sessionId: number, signal?: AbortSignal) =>
    apiRequest<UploadSession>(`/evidence/uploads/${sessionId}`, { signal }),

  uploadChunk: (sessionId: number, index: number, chunk: Blob, signal?: AbortSignal) => {
    const form = new FormData()
    form.append('index', String(index))
    form.append('chunk', chunk, 'chunk.bin')
    return apiRequest<UploadSession>(`/evidence/uploads/${sessionId}/chunks`, {
      method: 'POST',
      body: form,
      signal,
    })
  },

  completeUpload: (sessionId: number, clientSha256: string | null = null) =>
    apiRequest<UploadComplete>(`/evidence/uploads/${sessionId}/complete`, {
      method: 'POST',
      body: { clientSha256: clientSha256 },
    }),

  abortUpload: (sessionId: number) =>
    apiRequest<UploadSession>(`/evidence/uploads/${sessionId}`, { method: 'DELETE' }),

  get: (evidenceId: number, signal?: AbortSignal) =>
    apiRequest<EvidenceDetail>(`/evidence/${evidenceId}`, { signal }),

  custody: (evidenceId: number, params: CustodyListParams = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<EvidenceCustodyEntry>>(
      `/evidence/${evidenceId}/custody${toQuery({ ...params })}`,
      { signal },
    ),

  verify: (evidenceId: number) =>
    apiRequest<EvidenceSummary>(`/evidence/${evidenceId}/verify`, { method: 'POST' }),

  download: (evidenceId: number, signal?: AbortSignal) =>
    apiRequest<Blob>(`/evidence/${evidenceId}/download`, {
      responseType: 'blob',
      signal,
    }),

  deleteRawDump: (evidenceId: number) =>
    apiRequest<RawDumpDeletionResult>(`/evidence/${evidenceId}/raw-dump/deletion`, {
      method: 'POST',
    }),
}
