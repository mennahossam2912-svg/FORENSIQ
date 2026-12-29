import { useId } from 'react'
import type {
  InputHTMLAttributes,
  ReactNode,
  SelectHTMLAttributes,
  TextareaHTMLAttributes,
} from 'react'
import { cn } from '../../lib/cn'

const controlClasses =
  'w-full rounded border border-line bg-base px-3 text-sm text-ink placeholder:text-muted/70 ' +
  'transition-colors hover:border-muted/60 focus:border-accent focus:outline-none ' +
  'aria-[invalid=true]:border-critical disabled:cursor-not-allowed disabled:opacity-60'

export function Field({
  label,
  htmlFor,
  hint,
  error,
  required,
  children,
}: {
  label: string
  htmlFor: string
  hint?: string
  error?: string
  required?: boolean
  children: ReactNode
}) {
  return (
    <div>
      <label className="field-label" htmlFor={htmlFor}>
        {label}
        {required ? <span className="ml-1 text-accent">*</span> : null}
      </label>
      {children}
      {hint && !error ? (
        <p className="mt-1 text-xs text-muted" id={`${htmlFor}-hint`}>
          {hint}
        </p>
      ) : null}
      {error ? (
        <p className="mt-1 text-xs text-critical" id={`${htmlFor}-error`} role="alert">
          {error}
        </p>
      ) : null}
    </div>
  )
}

export interface TextInputProps extends InputHTMLAttributes<HTMLInputElement> {
  invalid?: boolean
}

export function TextInput({ className, invalid, ...rest }: TextInputProps) {
  return (
    <input
      className={cn(controlClasses, 'h-10', className)}
      aria-invalid={invalid || undefined}
      {...rest}
    />
  )
}

export interface TextAreaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  invalid?: boolean
}

export function TextArea({ className, invalid, ...rest }: TextAreaProps) {
  return (
    <textarea
      className={cn(controlClasses, 'min-h-24 py-2', className)}
      aria-invalid={invalid || undefined}
      {...rest}
    />
  )
}

export interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  invalid?: boolean
}

export function Select({ className, invalid, children, ...rest }: SelectProps) {
  return (
    <select
      className={cn(controlClasses, 'h-10 cursor-pointer', className)}
      aria-invalid={invalid || undefined}
      {...rest}
    >
      {children}
    </select>
  )
}

export function Checkbox({
  label,
  id,
  className,
  ...rest
}: InputHTMLAttributes<HTMLInputElement> & { label: string; id?: string }) {
  const generated = useId()
  const inputId = id ?? generated

  return (
    <label
      className={cn('inline-flex cursor-pointer items-center gap-2 text-sm text-ink', className)}
      htmlFor={inputId}
    >
      <input
        id={inputId}
        type="checkbox"
        className="h-4 w-4 rounded-sm border border-line bg-base accent-accent"
        {...rest}
      />
      {label}
    </label>
  )
}
