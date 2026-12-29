import { AlertTriangle, Inbox, RefreshCw, WifiOff } from 'lucide-react'
import type { ReactNode } from 'react'
import { Button } from './Button'

export function Spinner({ label = 'Loading' }: { label?: string }) {
  return (
    <div className="flex items-center gap-2 text-sm text-muted" role="status" aria-live="polite">
      <span
        aria-hidden="true"
        className="h-4 w-4 animate-spin rounded-full border-2 border-line border-t-accent"
      />
      {label}
    </div>
  )
}

export function Skeleton({ className = '' }: { className?: string }) {
  return (
    <div
      aria-hidden="true"
      className={`animate-pulse rounded bg-surface-2 ${className}`}
    />
  )
}

export function EmptyState({
  title,
  description,
  action,
  icon,
}: {
  title: string
  description?: string
  action?: ReactNode
  icon?: ReactNode
}) {
  return (
    <div className="flex flex-col items-center justify-center px-6 py-12 text-center">
      <span className="mb-3 text-muted" aria-hidden="true">
        {icon ?? <Inbox className="h-6 w-6" />}
      </span>
      <p className="text-sm font-semibold text-ink">{title}</p>
      {description ? <p className="mt-1 max-w-md text-xs text-muted">{description}</p> : null}
      {action ? <div className="mt-4">{action}</div> : null}
    </div>
  )
}

export function ErrorState({
  title = 'Something went wrong',
  message,
  onRetry,
  offline = false,
}: {
  title?: string
  message?: string
  onRetry?: () => void
  offline?: boolean
}) {
  return (
    <div className="flex flex-col items-center justify-center px-6 py-12 text-center">
      <span className="mb-3 text-critical" aria-hidden="true">
        {offline ? <WifiOff className="h-6 w-6" /> : <AlertTriangle className="h-6 w-6" />}
      </span>
      <p className="text-sm font-semibold text-ink">{title}</p>
      {message ? <p className="mt-1 max-w-md text-xs text-muted">{message}</p> : null}
      {onRetry ? (
        <div className="mt-4">
          <Button
            variant="secondary"
            size="sm"
            icon={<RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />}
            onClick={onRetry}
          >
            Try again
          </Button>
        </div>
      ) : null}
    </div>
  )
}

export function InlineNotice({
  tone = 'neutral',
  title,
  children,
}: {
  tone?: 'neutral' | 'accent' | 'critical'
  title?: string
  children: ReactNode
}) {
  const classes =
    tone === 'critical'
      ? 'border-critical/60 bg-critical/10 text-critical'
      : tone === 'accent'
        ? 'border-accent/50 bg-accent/10 text-ink'
        : 'border-line bg-surface-2 text-muted'

  return (
    <div className={`rounded border px-3 py-2.5 text-xs ${classes}`} role="note">
      {title ? <p className="mb-0.5 font-semibold">{title}</p> : null}
      <div className="text-ink/90">{children}</div>
    </div>
  )
}
