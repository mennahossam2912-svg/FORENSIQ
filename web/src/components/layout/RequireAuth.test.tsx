import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { RequireAuth } from './PublicLayout'

const authState = { status: 'loading' as 'loading' | 'authenticated' | 'anonymous' }
vi.mock('../../auth/AuthProvider', () => ({ useAuth: () => authState }))

describe('RequireAuth', () => {
  it('shows loading state while session is restoring', () => {
    authState.status = 'loading'
    render(<MemoryRouter initialEntries={['/dashboard']}><Routes><Route element={<RequireAuth><div>secret</div></RequireAuth>}><Route path="/dashboard" element={<div>secret</div>} /></Route><Route path="/login" element={<div>login</div>} /></Routes></MemoryRouter>)
    expect(screen.getByText(/Checking session/i)).toBeInTheDocument()
  })

  it('redirects anonymous users to login', async () => {
    authState.status = 'anonymous'
    render(<MemoryRouter initialEntries={['/dashboard']}><Routes><Route element={<RequireAuth><div>secret</div></RequireAuth>}><Route path="/dashboard" element={<div>secret</div>} /></Route><Route path="/login" element={<div>login-page</div>} /></Routes></MemoryRouter>)
    expect(await screen.findByText('login-page')).toBeInTheDocument()
  })

  it('renders protected content for authenticated users', async () => {
    authState.status = 'authenticated'
    render(<MemoryRouter initialEntries={['/dashboard']}><Routes><Route element={<RequireAuth><div>secret</div></RequireAuth>}><Route path="/dashboard" element={<div>secret</div>} /></Route><Route path="/login" element={<div>login-page</div>} /></Routes></MemoryRouter>)
    expect(await screen.findByText('secret')).toBeInTheDocument()
  })
})
