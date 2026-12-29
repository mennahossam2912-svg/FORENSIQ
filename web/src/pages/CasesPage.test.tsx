import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { CasesPage } from './CasesPage'

vi.mock('../api/workspaces', () => ({ workspacesApi: { list: vi.fn().mockResolvedValue({ items: [], page:1,pageSize:100,totalCount:0,totalPages:1,hasNextPage:false,hasPreviousPage:false }) } }))

const list = vi.fn()
vi.mock('../api/cases', () => ({ casesApi: { list: (...args: unknown[]) => list(...args) } }))

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/cases']}><CasesPage /></MemoryRouter></QueryClientProvider>)
}

describe('CasesPage states', () => {
  it('renders empty state', async () => {
    list.mockResolvedValueOnce({ items: [], page:1,pageSize:20,totalCount:0,totalPages:1,hasNextPage:false,hasPreviousPage:false })
    renderPage()
    expect(await screen.findByText('No cases yet')).toBeInTheDocument()
  })

  it('renders error state', async () => {
    list.mockRejectedValueOnce(new Error('boom'))
    renderPage()
    expect(await screen.findByText('Could not load cases')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument()
  })
})
