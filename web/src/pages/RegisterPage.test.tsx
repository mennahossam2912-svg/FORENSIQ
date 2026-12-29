import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { RegisterPage } from './RegisterPage'

vi.mock('../api/auth', () => ({ authApi: { register: vi.fn() } }))
vi.mock('../components/ui/Toast', () => ({ useToast: () => ({ toast: vi.fn() }) }))

describe('RegisterPage password helper', () => {
  it('fills password and confirm with a strong generated password', async () => {
    render(<MemoryRouter><RegisterPage /></MemoryRouter>)
    const suggest = screen.getByRole('button', { name: /suggest a strong password/i })
    await userEvent.click(suggest)
    const password = screen.getByLabelText(/^Password/i) as HTMLInputElement
    const confirm = screen.getByLabelText(/Confirm password/i) as HTMLInputElement
    expect(password.value).toHaveLength(20)
    expect(confirm.value).toBe(password.value)
    expect(password.type).toBe('text') // shown once
    expect(screen.getByText(/Save it in your password manager/i)).toBeInTheDocument()
  })
})
