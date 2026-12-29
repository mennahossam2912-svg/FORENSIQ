import { Moon, Sun } from 'lucide-react'
import { useTheme } from '../../theme/ThemeProvider'

export function ThemeToggle({ compact = false }: { compact?: boolean }) {
  const { theme, toggleTheme } = useTheme()
  const next = theme === 'dark' ? 'light' : 'dark'
  const Icon = theme === 'dark' ? Sun : Moon

  if (compact) {
    return (
      <button
        type="button"
        onClick={toggleTheme}
        aria-label={`Switch to ${next} theme`}
        title={`Switch to ${next} theme`}
        className="rounded p-1.5 text-muted hover:bg-surface-2 hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
      >
        <Icon className="h-4 w-4" aria-hidden="true" />
      </button>
    )
  }

  return (
    <button
      type="button"
      onClick={toggleTheme}
      className="flex w-full items-center justify-between gap-2 rounded px-2 py-1.5 text-left text-sm text-ink hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
      role="menuitem"
    >
      <span className="flex items-center gap-2">
        <Icon className="h-4 w-4 text-muted" aria-hidden="true" />
        {theme === 'dark' ? 'Light theme' : 'Dark theme'}
      </span>
      <span className="text-[10px] uppercase tracking-wide text-muted">{theme}</span>
    </button>
  )
}
