import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { EvidenceListPage } from './EvidenceListPage'

const casesList = vi.fn()
const evidenceList = vi.fn()

vi.mock('../api/cases', () => ({ casesApi: { list: (...args: unknown[]) => casesList(...args) } }))
vi.mock('../api/evidence', () => ({ evidenceApi: { list: (...args: unknown[]) => evidenceList(...args) } }))

const casePage = {
  items: [
    {
      id: 7,
      caseNumber: 'CASE-2026-00000001',
      title: 'Memory triage',
      description: null,
      workspaceId: 1,
      workspaceName: 'Lab',
      status: 1,
      priority: 2,
      referenceNumber: null,
      tags: [],
      createdByUserId: 1,
      createdByName: 'Supervisor',
      assignedInvestigators: [],
      createdAtUtc: '2026-12-16T10:00:00Z',
      updatedAtUtc: '2026-12-16T10:00:00Z',
      closedAtUtc: null,
      rowVersion: 'AAAAAAAAAAA=',
    },
  ],
  page: 1,
  pageSize: 100,
  totalCount: 1,
  totalPages: 1,
  hasNextPage: false,
}

const evidencePage = {
  items: [
    {
      id: 101,
      caseId: 7,
      fileName: 'capture.raw',
      description: null,
      evidenceType: 0,
      evidenceStatus: 2,
      sizeBytes: 4096,
      integrityHash: 'a'.repeat(64),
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
    },
  ],
  page: 1,
  pageSize: 20,
  totalCount: 1,
  totalPages: 1,
  hasNextPage: false,
}

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/evidence']}>
        <EvidenceListPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('EvidenceListPage', () => {
  it('renders real evidence returned for the selected case', async () => {
    casesList.mockResolvedValue(casePage)
    evidenceList.mockResolvedValue(evidencePage)
    renderPage()

    expect(await screen.findByText('capture.raw')).toBeInTheDocument()
    expect(screen.getByText('EVO-101')).toBeInTheDocument()
    expect(evidenceList).toHaveBeenCalledWith(
      7,
      expect.objectContaining({ page: 1, pageSize: 20 }),
      expect.any(AbortSignal),
    )
  })

  it('shows a retryable error when the evidence API fails', async () => {
    casesList.mockResolvedValue(casePage)
    evidenceList.mockRejectedValue(new Error('evidence unavailable'))
    renderPage()

    expect(await screen.findByText('Could not load evidence')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument()
  })
})
