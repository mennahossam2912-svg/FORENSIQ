import { beforeEach, describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { EvidenceUploadPage } from './EvidenceUploadPage'
import { ToastProvider } from '../components/ui/Toast'

const casesList = vi.fn()
const startUpload = vi.fn()
const uploadChunk = vi.fn()
const completeUpload = vi.fn()
const getSession = vi.fn()
const abortUpload = vi.fn()

vi.mock('../api/cases', () => ({ casesApi: { list: (...args: unknown[]) => casesList(...args) } }))
vi.mock('../api/evidence', () => ({
  evidenceApi: {
    startUpload: (...args: unknown[]) => startUpload(...args),
    uploadChunk: (...args: unknown[]) => uploadChunk(...args),
    completeUpload: (...args: unknown[]) => completeUpload(...args),
    getSession: (...args: unknown[]) => getSession(...args),
    abortUpload: (...args: unknown[]) => abortUpload(...args),
  },
}))

const session = {
  id: 55,
  evidenceId: 101,
  status: 0,
  chunkSizeBytes: 4 * 1024 * 1024,
  totalChunks: 1,
  totalBytes: 4,
  receivedBytes: 0,
  receivedChunks: [],
  expiresAtUtc: '2026-12-17T11:00:00Z',
  createdAtUtc: '2026-12-16T11:00:00Z',
  lastActivityAtUtc: '2026-12-16T11:00:00Z',
  completedAtUtc: null,
  failureReason: null,
}

const completedEvidence = {
  id: 101,
  caseId: 7,
  fileName: 'sample.raw',
  description: null,
  evidenceType: 0,
  evidenceStatus: 2,
  sizeBytes: 4,
  integrityHash: 'c'.repeat(64),
  hashAlgorithm: 'SHA-256',
  uploadedAtUtc: '2026-12-16T11:00:00Z',
  verifiedAtUtc: null,
  rawDumpDeletionOutcome: 0,
  rawDumpDeletedAtUtc: null,
  rawDumpDeletionMethod: null,
  rawDumpDeletionVerification: null,
  rawDumpAvailable: true,
  uploadedByUserId: 1,
  uploadedByName: 'Supervisor',
  createdAtUtc: '2026-12-16T11:00:00Z',
  updatedAtUtc: '2026-12-16T11:00:00Z',
}

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter initialEntries={['/evidence/upload?caseId=7']}>
          <EvidenceUploadPage />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
}

describe('EvidenceUploadPage', () => {
  beforeEach(() => {
    window.localStorage.clear()
    casesList.mockResolvedValue({
      items: [{ id: 7, caseNumber: 'CASE-2026-00000001', title: 'Memory triage' }],
      page: 1,
      pageSize: 100,
      totalCount: 1,
      totalPages: 1,
      hasNextPage: false,
    })
  })

  it('uploads real chunks and shows the server-computed hash', async () => {
    const user = userEvent.setup()
    startUpload.mockResolvedValue({ evidence: completedEvidence, session })
    uploadChunk.mockResolvedValue({
      ...session,
      status: 3,
      receivedBytes: 4,
      receivedChunks: [0],
      completedAtUtc: '2026-12-16T11:00:02Z',
    })
    completeUpload.mockResolvedValue({
      evidence: completedEvidence,
      session: { ...session, status: 3, receivedBytes: 4, receivedChunks: [0] },
    })

    renderPage()
    const input = document.querySelector('#evidence-file') as HTMLInputElement
    await user.upload(input, new File(['test'], 'sample.raw', { type: 'application/octet-stream' }))
    await user.click(screen.getByRole('button', { name: /confirm & upload/i }))

    expect(await screen.findByTestId('server-sha256')).toHaveTextContent('c'.repeat(64))
    expect(startUpload).toHaveBeenCalledWith(
      7,
      expect.objectContaining({
        fileName: 'sample.raw',
        sizeBytes: 4,
        chunkSizeBytes: 4 * 1024 * 1024,
        totalChunks: 1,
        evidenceType: 0,
      }),
    )
    expect(uploadChunk).toHaveBeenCalledWith(55, 0, expect.any(Blob), expect.any(AbortSignal))
    expect(completeUpload).toHaveBeenCalledWith(55)
  })

  it('does not start without a supported file', async () => {
    renderPage()

    expect(await screen.findByRole('button', { name: /confirm & upload/i })).toBeDisabled()
    expect(startUpload).not.toHaveBeenCalled()
  })
})
