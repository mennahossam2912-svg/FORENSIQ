import { ShieldCheck } from 'lucide-react'
import { cn } from '../../lib/cn'

export function Logo({ compact = false }: { compact?: boolean }) {
  return (
    <span className="flex items-center gap-2.5">
      <span
        aria-hidden="true"
        className="flex h-8 w-8 shrink-0 items-center justify-center rounded-sm bg-accent font-mono text-base font-bold text-accent-ink"
      >
        F
      </span>
      {compact ? null : (
        <span className="leading-tight">
          <span className="block text-sm font-bold tracking-tight text-ink">ForensIQ</span>
          <span className="flex items-center gap-1 text-[9px] font-semibold uppercase tracking-[0.18em] text-muted">
            <ShieldCheck className="h-2.5 w-2.5" aria-hidden="true" />
            Memory forensics
          </span>
        </span>
      )}
    </span>
  )
}

export function LogoOnDark({ compact = false }: { compact?: boolean }) {
  return (
    <span className={cn('flex items-center gap-2.5', compact && 'justify-center')}>
      <span
        aria-hidden="true"
        className="flex h-8 w-8 shrink-0 items-center justify-center rounded-sm bg-accent font-mono text-base font-bold text-accent-ink"
      >
        F
      </span>
      {compact ? null : (
        <span className="leading-tight">
          <span className="block text-sm font-bold tracking-tight text-sidebar-ink">ForensIQ</span>
          <span className="flex items-center gap-1 text-[9px] font-semibold uppercase tracking-[0.18em] text-sidebar-muted">
            <ShieldCheck className="h-2.5 w-2.5" aria-hidden="true" />
            Memory forensics
          </span>
        </span>
      )}
    </span>
  )
}
