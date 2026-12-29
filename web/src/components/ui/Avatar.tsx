import { cn } from '../../lib/cn'
import { initials } from '../../lib/format'

export function Avatar({
  name,
  size = 'md',
  className,
}: {
  name: string
  size?: 'sm' | 'md' | 'lg'
  className?: string
}) {
  const sizes = {
    sm: 'h-7 w-7 text-[10px]',
    md: 'h-9 w-9 text-xs',
    lg: 'h-14 w-14 text-base',
  }

  return (
    <span
      aria-hidden="true"
      className={cn(
        'inline-flex shrink-0 items-center justify-center rounded-full border border-accent/40 bg-accent/15 font-mono font-semibold uppercase text-accent',
        sizes[size],
        className,
      )}
    >
      {initials(name) || '?'}
    </span>
  )
}
