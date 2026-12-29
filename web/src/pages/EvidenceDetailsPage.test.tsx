import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { EvidenceDetailsPage } from './EvidenceDetailsPage'
import { ToastProvider } from '../components/ui/Toast'

const getEvidence = vi.fn()
const getCustody = vi.fn()
const getCase = vi.fn()

vi.mock('../api/evidence', () => ({
  evidenceApi: {
    get: (...args: unknown[]) => getEvidence(...args),
    custody: (...args: unknown[]) => getCustody(...args),
    verify: vi.fn(),
    download: vi.fn(),
    deleteRawDump: vi.fn(),
  },
}))
vi.mock('../api/cases', () => ({ casesApi: { get: (...args: unknown[]) => getCase(...args) } }))

function evidence(overrides: Partial<Record<string, unknown>> = {}) {
  return {
    id: 101,
    caseId: 7,
    fileName: 'capture.raw',
    description: 'WinPmem acquisition',
    evidenceType: 0,
    evidenceStatus: 2,
    sizeBytes: 4096,
    integrityHash: 'b'.repeat(64),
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
    ...overrides,
  }
}

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter initialEntries={['/evidence/101']}>
          <Routes>
            <Route path="/evidence/:evidenceId" element={<EvidenceDetailsPage />} />
          </Routes>
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
}

describe('EvidenceDetailsPage', () => {
  it('shows a confirmed deletion without offering the deleted bytes', async () => {
    getEvidence.mockResolvedValue({
      evidence: evidence({
        rawDumpDeletionOutcome: 1,
        rawDumpDeletedAtUtc: '2026-12-16T12:00:00Z',
        rawDumpDeletionMethod: 'FileSystem.Delete',
        rawDumpDeletionVerification: 'file absent after delete',
        rawDumpAvailable: false,
      }),
      uploadSession: null,
      recentCustody: [],
    })
    getCustody.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 1, hasNextPage: false })
    getCase.mockResolvedValue({ case: { caseNumber: 'CASE-2026-00000001', title: 'Memory triage' } })

    renderPage()

    expect(await screen.findByText('b'.repeat(64))).toBeInTheDocument()
    expect(screen.getByText('Raw memory image deleted')).toBeInTheDocument()
    expect(screen.getAllByText(/A new upload is required because the raw dump is deleted after processing/).length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: /download raw dump/i })).toBeDisabled()
  })

  it('allows download only when the backend reports a retained image', async () => {
    getEvidence.mockResolvedValue({
      evidence: evidence(),
      uploadSession: null,
      recentCustody: [],
    })
    getCustody.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 1, hasNextPage: false })
    getCase.mockResolvedValue({ case: { caseNumber: 'CASE-2026-00000001', title: 'Memory triage' } })

    renderPage()

    expect(await screen.findByText(/The raw memory image is still stored/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /download raw dump/i })).toBeEnabled()
    expect(screen.getByRole('button', { name: /re-verify hash/i })).toBeEnabled()
  })
})
