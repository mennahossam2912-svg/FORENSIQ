import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { CreateCasePage } from './CreateCasePage'

vi.mock('../api/cases', () => ({ casesApi: { create: vi.fn() } }))
vi.mock('../api/workspaces', () => ({ workspacesApi: { list: vi.fn().mockResolvedValue({ items: [{ id: 1, name: 'Demo Workspace', role: 0 }], page:1,pageSize:20,totalCount:1,totalPages:1,hasNextPage:false,hasPreviousPage:false }), members: vi.fn().mockResolvedValue({ items: [], page:1,pageSize:100,totalCount:0,totalPages:1,hasNextPage:false,hasPreviousPage:false }) } }))
vi.mock('../components/ui/Toast', () => ({ useToast: () => ({ toast: vi.fn() }) }))

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(<QueryClientProvider client={client}><MemoryRouter><CreateCasePage /></MemoryRouter></QueryClientProvider>)
}

describe('CreateCasePage', () => {
  it('validates required fields before submit', async () => {
    renderPage()
    // wait for workspaces to load
    await screen.findByRole('option', { name: /Demo Workspace/i })
    await userEvent.click(screen.getByRole('button', { name: /create case/i }))
    // Workspace is auto-selected when workspaces load; title is still required.
    expect(await screen.findByText('Enter a case title.')).toBeInTheDocument()
    expect(screen.queryByText('Select a workspace.')).not.toBeInTheDocument()
  })
})

