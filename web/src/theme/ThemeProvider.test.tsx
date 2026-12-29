import { describe, expect, it } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { ThemeProvider } from '../theme/ThemeProvider'
import { useTheme } from '../theme/ThemeProvider'

function Probe() {
  const { theme, toggleTheme } = useTheme()
  return (
    <div>
      <span data-testid="theme">{theme}</span>
      <button onClick={toggleTheme}>toggle</button>
    </div>
  )
}

describe('ThemeProvider', () => {
  it('defaults to dark and toggles/persists per user', async () => {
    window.localStorage.clear()
    document.documentElement.dataset.theme = ''
    window.localStorage.setItem('forensiq.theme.user', '42')
    render(<MemoryRouter><ThemeProvider><Probe /></ThemeProvider></MemoryRouter>)
    expect(screen.getByTestId('theme').textContent).toBe('dark')
    await userEvent.click(screen.getByRole('button', { name: 'toggle' }))
    expect(screen.getByTestId('theme').textContent).toBe('light')
    expect(document.documentElement.dataset.theme).toBe('light')
    expect(window.localStorage.getItem('forensiq.theme.42')).toBe('light')

    // different user gets own preference (defaults to dark when no saved preference)
    window.dispatchEvent(new CustomEvent('forensiq:theme-user', { detail: '99' }))
    expect(await screen.findByText('dark')).toBeInTheDocument()
    expect(window.localStorage.getItem('forensiq.theme.99')).toBe('dark')
  })
})

