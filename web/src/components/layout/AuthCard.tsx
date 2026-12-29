import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'

export function AuthCard({
  title,
  subtitle,
  children,
  footer,
  wide = false,
}: {
  title: string
  subtitle?: ReactNode
  children: ReactNode
  footer?: ReactNode
  wide?: boolean
}) {
  return (
    <div className={`mx-auto w-full ${wide ? 'max-w-xl' : 'max-w-md'} px-4 py-12 sm:px-6`}>
      <div className="mb-6 text-center">
        <Link
          to="/"
          className="inline-flex items-center gap-2 rounded focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-accent"
        >
          <span
            aria-hidden="true"
            className="flex h-9 w-9 items-center justify-center rounded-sm bg-accent font-mono text-lg font-bold text-accent-ink"
          >
            F
          </span>
          <span className="text-left leading-tight">
            <span className="block text-sm font-bold tracking-tight text-ink">ForensIQ</span>
            <span className="block text-[9px] font-semibold uppercase tracking-[0.18em] text-muted">
              Memory forensics
            </span>
          </span>
        </Link>
      </div>

      <div className="surface-panel border-t-2 border-t-accent p-6">
        <h1 className="text-xl font-semibold tracking-tight text-ink">{title}</h1>
        {subtitle ? <div className="mt-1.5 text-sm text-muted">{subtitle}</div> : null}
        <div className="mt-5">{children}</div>
      </div>

      {footer ? <div className="mt-4 text-center text-xs text-muted">{footer}</div> : null}
    </div>
  )
}

/** Generic inline form error, announced to assistive tech. */
export function FormError({ children }: { children: ReactNode }) {
  if (!children) {
    return null
  }
  return (
    <div
      role="alert"
      className="rounded border border-critical/60 bg-critical/10 px-3 py-2.5 text-xs text-critical"
    >
      {children}
    </div>
  )
}

export function FormSuccess({ children }: { children: ReactNode }) {
  return (
    <div
      role="status"
      className="rounded border border-status-success/50 bg-status-success/10 px-3 py-2.5 text-xs text-status-success"
    >
      {children}
    </div>
  )
}
