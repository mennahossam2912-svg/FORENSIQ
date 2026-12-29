import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import type { BadgeTone } from '../../lib/labels'

const toneClasses: Record<BadgeTone, string> = {
  neutral: 'border-line bg-surface-2 text-muted',
  accent: 'border-accent/60 bg-accent/10 text-accent',
  success: 'border-status-success/50 bg-status-success/10 text-status-success',
  critical: 'border-status-critical/60 bg-status-critical/10 text-status-critical',
  high: 'border-status-high/50 bg-status-high/10 text-status-high',
  medium: 'border-status-medium/50 bg-status-medium/10 text-status-medium',
  low: 'border-status-low/50 bg-transparent text-status-low',
  outline: 'border-line bg-transparent text-muted',
}

/**
 * A status/priority badge. The label is always rendered as text, so colour is never the only
 * carrier of meaning (docs/UI_DESIGN_SPEC.md section 2).
 */
export function Badge({
  tone = 'neutral',
  children,
  className,
  dot = false,
}: {
  tone?: BadgeTone
  children: ReactNode
  className?: string
  dot?: boolean
}) {
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1.5 whitespace-nowrap rounded-sm border px-2 py-0.5 text-[11px] font-semibold uppercase tracking-wide',
        toneClasses[tone],
        className,
      )}
    >
      {dot ? <span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" /> : null}
      {children}
    </span>
  )
}
