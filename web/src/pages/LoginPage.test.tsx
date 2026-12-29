import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { LoginPage } from './LoginPage'

const login = vi.fn()
vi.mock('../auth/AuthProvider', () => ({ useAuth: () => ({ login, status: 'anonymous' }) }))
vi.mock('../components/ui/Toast', () => ({ useToast: () => ({ toast: vi.fn() }) }))

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(<QueryClientProvider client={client}><MemoryRouter><LoginPage /></MemoryRouter></QueryClientProvider>)
}

describe('LoginPage', () => {
  it('shows validation and auth error messages', async () => {
    login.mockReset()
    renderPage()
    await userEvent.click(screen.getByRole('button', { name: /^sign in$/i }))
    expect(await screen.findByText('Enter your password.')).toBeInTheDocument()

    await userEvent.type(screen.getByLabelText(/^Email/i), 'supervisor@forensiq.local')
    await userEvent.type(screen.getByLabelText(/^Password/i), 'bad-password')
    const { ApiError } = await import('../lib/http')
    login.mockRejectedValueOnce(new ApiError(401, { title: 'Unauthorized', status: 401, detail: 'Invalid email or password.' }))
    await userEvent.click(screen.getByRole('button', { name: /^sign in$/i }))
    expect(await screen.findByText('Invalid email or password.')).toBeInTheDocument()
  })
})
