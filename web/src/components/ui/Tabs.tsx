import { cn } from '../../lib/cn'

export interface TabItem {
  id: string
  label: string
  disabled?: boolean
  hint?: string
}

export function Tabs({
  items,
  value,
  onChange,
  label = 'Sections',
}: {
  items: TabItem[]
  value: string
  onChange: (id: string) => void
  label?: string
}) {
  return (
    <div
      role="tablist"
      aria-label={label}
      className="flex flex-wrap items-center gap-1 border-b border-line"
    >
      {items.map((item) => {
        const selected = item.id === value
        return (
          <button
            key={item.id}
            type="button"
            role="tab"
            aria-selected={selected}
            aria-disabled={item.disabled || undefined}
            disabled={item.disabled}
            title={item.disabled ? (item.hint ?? 'Not available yet') : undefined}
            onClick={() => onChange(item.id)}
            className={cn(
              'relative -mb-px border-b-2 px-3 py-2.5 text-sm font-medium transition-colors',
              'focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent',
              selected
                ? 'border-accent text-ink'
                : 'border-transparent text-muted hover:text-ink',
              item.disabled && 'cursor-not-allowed text-muted/60 hover:text-muted/60',
            )}
          >
            {item.label}
            {item.disabled ? (
              <span className="ml-1.5 text-[10px] uppercase tracking-wide">(soon)</span>
            ) : null}
          </button>
        )
      })}
    </div>
  )
}
