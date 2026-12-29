import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Button } from './Button'

/**
 * Page-number pagination with a bounded window. The API caps page size at 100; this control only
 * ever changes the page, never the size beyond what the page offers.
 */
export function Pagination({
  page,
  totalPages,
  totalCount,
  onPageChange,
}: {
  page: number
  totalPages: number
  totalCount: number
  onPageChange: (page: number) => void
}) {
  if (totalCount === 0) {
    return null
  }

  const pages: number[] = []
  const start = Math.max(1, Math.min(page - 2, totalPages - 4))
  const end = Math.min(totalPages, start + 4)
  for (let index = start; index <= end; index += 1) {
    pages.push(index)
  }

  return (
    <nav
      className="flex flex-wrap items-center justify-between gap-3 border-t border-line px-4 py-3"
      aria-label="Pagination"
    >
      <p className="text-xs text-muted">
        Page <span className="font-mono text-ink">{page}</span> of{' '}
        <span className="font-mono text-ink">{Math.max(totalPages, 1)}</span> ·{' '}
        <span className="font-mono text-ink">{totalCount}</span> total
      </p>
      <div className="flex items-center gap-1">
        <Button
          size="sm"
          variant="ghost"
          aria-label="Previous page"
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
          icon={<ChevronLeft className="h-3.5 w-3.5" aria-hidden="true" />}
        />
        {pages.map((number) => (
          <Button
            key={number}
            size="sm"
            variant={number === page ? 'primary' : 'ghost'}
            aria-current={number === page ? 'page' : undefined}
            onClick={() => onPageChange(number)}
            className="min-w-8 font-mono"
          >
            {number}
          </Button>
        ))}
        <Button
          size="sm"
          variant="ghost"
          aria-label="Next page"
          disabled={page >= totalPages}
          onClick={() => onPageChange(page + 1)}
          icon={<ChevronRight className="h-3.5 w-3.5" aria-hidden="true" />}
        />
      </div>
    </nav>
  )
}
