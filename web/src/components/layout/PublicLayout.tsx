import { Link, Navigate, Outlet, useLocation } from 'react-router-dom'
import type { ReactNode } from 'react'
import { useAuth } from '../../auth/AuthProvider'
import { LogoOnDark } from './Logo'
import { ThemeToggle } from '../ui/ThemeToggle'
import { Spinner } from '../ui/Feedback'

export function PublicLayout() {
  return (
    <div className="flex min-h-screen flex-col bg-base">
      <header className="border-b border-line bg-surface">
        <div className="mx-auto flex h-16 w-full max-w-6xl items-center justify-between gap-4 px-4 sm:px-6">
          <Link
            to="/"
            className="rounded focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-accent"
            aria-label="ForensIQ home"
          >
            <span className="flex items-center gap-2.5">
              <span
                aria-hidden="true"
                className="flex h-8 w-8 items-center justify-center rounded-sm bg-accent font-mono text-base font-bold text-accent-ink"
              >
                F
              </span>
              <span className="leading-tight">
                <span className="block text-sm font-bold tracking-tight text-ink">ForensIQ</span>
                <span className="block text-[9px] font-semibold uppercase tracking-[0.18em] text-muted">
                  Memory forensics
                </span>
              </span>
            </span>
          </Link>

          <nav aria-label="Account" className="flex items-center gap-2">
            <ThemeToggle compact />
            <Link
              to="/login"
              className="rounded px-3 py-1.5 text-sm font-medium text-ink hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            >
              Sign in
            </Link>
            <Link
              to="/register"
              className="rounded bg-accent px-3 py-1.5 text-sm font-semibold text-accent-ink hover:bg-accent-strong focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            >
              Create account
            </Link>
          </nav>
        </div>
      </header>

      <main className="flex-1">
        <Outlet />
      </main>
    </div>
  )
}

/** Full-page loading state used while the refresh cookie is checked. */
export function AuthBootScreen({ label = 'Checking session…' }: { label?: string }) {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 bg-base">
      <LogoOnDark />
      <div className="rounded-md border border-line bg-surface px-4 py-3">
        <Spinner label={label} />
      </div>
    </div>
  )
}

export function RequireAuth({ children }: { children: ReactNode }) {
  const { status } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <AuthBootScreen />
  }

  if (status === 'anonymous') {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  }

  return <>{children}</>
}
