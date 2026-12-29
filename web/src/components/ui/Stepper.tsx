import { Check } from 'lucide-react'
import { cn } from '../../lib/cn'

export interface StepItem {
  id: string
  label: string
  state: 'complete' | 'current' | 'upcoming' | 'unavailable'
}

/**
 * Horizontal workflow stepper. Every state is supplied by the caller from real backend state; the
 * component never animates or fakes progress on its own.
 */
export function Stepper({ steps, label }: { steps: StepItem[]; label: string }) {
  return (
    <ol aria-label={label} className="flex flex-wrap items-start gap-x-1 gap-y-4">
      {steps.map((step, index) => (
        <li key={step.id} className="flex min-w-32 flex-1 items-start gap-2">
          <div className="flex flex-col items-center">
            <span
              className={cn(
                'flex h-6 w-6 items-center justify-center rounded-full border text-[11px] font-semibold',
                step.state === 'complete' && 'border-status-success bg-status-success/15 text-status-success',
                step.state === 'current' && 'border-accent bg-accent/15 text-accent',
                step.state === 'upcoming' && 'border-line bg-surface-2 text-muted',
                step.state === 'unavailable' && 'border-dashed border-line bg-transparent text-muted/70',
              )}
            >
              {step.state === 'complete' ? (
                <Check className="h-3.5 w-3.5" aria-hidden="true" />
              ) : (
                index + 1
              )}
            </span>
            {index < steps.length - 1 ? (
              <span
                aria-hidden="true"
                className={cn(
                  'mt-1 h-px w-8',
                  step.state === 'complete' ? 'bg-status-success/60' : 'bg-line',
                )}
              />
            ) : null}
          </div>
          <div className="min-w-0">
            <p
              className={cn(
                'text-xs font-semibold leading-tight',
                step.state === 'unavailable' ? 'text-muted/70' : 'text-ink',
              )}
            >
              {step.label}
            </p>
            <p className="mt-0.5 text-[10px] uppercase tracking-wide text-muted">
              {step.state === 'complete'
                ? 'Complete'
                : step.state === 'current'
                  ? 'Current'
                  : step.state === 'unavailable'
                    ? 'Not available yet'
                    : 'Upcoming'}
            </p>
          </div>
        </li>
      ))}
    </ol>
  )
}
