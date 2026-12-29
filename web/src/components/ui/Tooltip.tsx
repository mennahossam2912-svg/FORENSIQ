import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'

/**
 * Small hover/focus tooltip used for disabled navigation items. The trigger is not a link, so a
 * disabled destination can never be activated by keyboard or pointer.
 */
export function Tooltip({
  label,
  children,
  side = 'right',
  className,
}: {
  label: string
  children: ReactNode
  side?: 'right' | 'top'
  className?: string
}) {
  return (
    <span className={cn('group relative inline-flex w-full', className)}>
      {children}
      <span
        role="tooltip"
        className={cn(
          'pointer-events-none absolute z-40 whitespace-nowrap rounded-sm border border-line bg-surface-2 px-2 py-1 text-[11px] font-medium text-ink opacity-0 shadow-panel transition-opacity',
          'group-hover:opacity-100 group-focus-within:opacity-100',
          side === 'right' && 'left-full top-1/2 ml-2 -translate-y-1/2',
          side === 'top' && 'bottom-full left-1/2 mb-2 -translate-x-1/2',
        )}
      >
        {label}
      </span>
    </span>
  )
}
