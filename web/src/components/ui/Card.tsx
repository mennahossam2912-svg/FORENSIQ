import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'

export function Card({
  children,
  className,
  as: Component = 'section',
}: {
  children: ReactNode
  className?: string
  as?: 'section' | 'div' | 'article'
}) {
  return (
    <Component className={cn('surface-panel', className)}>{children}</Component>
  )
}

export function CardHeader({
  title,
  description,
  actions,
  className,
}: {
  title: ReactNode
  description?: ReactNode
  actions?: ReactNode
  className?: string
}) {
  return (
    <div
      className={cn(
        'flex flex-wrap items-start justify-between gap-3 border-b border-line px-4 py-3',
        className,
      )}
    >
      <div className="min-w-0">
        <h2 className="text-sm font-semibold text-ink">{title}</h2>
        {description ? <p className="mt-0.5 text-xs text-muted">{description}</p> : null}
      </div>
      {actions ? <div className="flex items-center gap-2">{actions}</div> : null}
    </div>
  )
}

export function CardBody({ children, className }: { children: ReactNode; className?: string }) {
  return <div className={cn('p-4', className)}>{children}</div>
}

export function StatCard({
  label,
  value,
  hint,
  unavailable = false,
  icon,
}: {
  label: string
  value: ReactNode
  hint?: ReactNode
  unavailable?: boolean
  icon?: ReactNode
}) {
  return (
    <div className="surface-panel p-4">
      <div className="flex items-start justify-between gap-2">
        <p className="text-[11px] font-semibold uppercase tracking-wider text-muted">{label}</p>
        {icon ? <span className="text-muted">{icon}</span> : null}
      </div>
      <p
        className={cn(
          'mt-2 font-mono text-2xl font-semibold',
          unavailable ? 'text-muted' : 'text-ink',
        )}
      >
        {unavailable ? '—' : value}
      </p>
      <p className="mt-1 text-xs text-muted">
        {unavailable ? 'Not available until its backend phase lands.' : (hint ?? '\u00a0')}
      </p>
    </div>
  )
}
