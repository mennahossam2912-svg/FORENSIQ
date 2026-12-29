import { useState } from 'react'
import { Check, Copy, Eye, EyeOff, RefreshCw, X } from 'lucide-react'
import { Button } from '../ui/Button'
import { Field, TextInput } from '../ui/Form'
import {
  checkPassword,
  generateStrongPassword,
  isPasswordAcceptable,
  passwordStrength,
  PASSWORD_MAX_LENGTH,
  PASSWORD_MIN_LENGTH,
} from '../../lib/password'

interface PasswordFieldsProps {
  password: string
  confirm: string
  onPasswordChange: (value: string) => void
  onConfirmChange: (value: string) => void
  passwordError?: string
  confirmError?: string
  passwordLabel?: string
  confirmLabel?: string
  passwordAutoComplete?: 'new-password' | 'current-password'
}

export function PasswordFields({
  password,
  confirm,
  onPasswordChange,
  onConfirmChange,
  passwordError,
  confirmError,
  passwordLabel = 'Password',
  confirmLabel = 'Confirm password',
  passwordAutoComplete = 'new-password',
}: PasswordFieldsProps) {
  const [showPassword, setShowPassword] = useState(false)
  const [copied, setCopied] = useState(false)
  const [suggested, setSuggested] = useState(false)
  const checks = checkPassword(password)
  const strength = passwordStrength(password)

  function handleSuggest() {
    const next = generateStrongPassword()
    onPasswordChange(next)
    onConfirmChange(next)
    setShowPassword(true)
    setSuggested(true)
    setCopied(false)
  }

  async function handleCopy() {
    if (!password) return
    try {
      await navigator.clipboard.writeText(password)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      // Clipboard may be unavailable; the password remains visible for manual copy.
      setCopied(false)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex items-end justify-between gap-3">
        <p className="text-[11px] font-semibold uppercase tracking-wider text-muted">Password</p>
        <Button
          type="button"
          variant="ghost"
          size="sm"
          icon={<RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />}
          onClick={handleSuggest}
          data-testid="suggest-password"
        >
          Suggest a strong password
        </Button>
      </div>

      <div className="grid gap-4 sm:grid-cols-2">
        <Field
          label={passwordLabel}
          htmlFor="password"
          required
          error={passwordError}
          hint={`${PASSWORD_MIN_LENGTH}–${PASSWORD_MAX_LENGTH} characters`}
        >
          <div className="relative">
            <TextInput
              id="password"
              name="password"
              type={showPassword ? 'text' : 'password'}
              autoComplete={passwordAutoComplete}
              value={password}
              invalid={Boolean(passwordError)}
              onChange={(event) => {
                onPasswordChange(event.target.value)
                setSuggested(false)
                setCopied(false)
              }}
              className="pr-10"
              spellCheck={false}
            />
            <button
              type="button"
              onClick={() => setShowPassword((shown) => !shown)}
              aria-label={showPassword ? 'Hide password' : 'Show password'}
              className="absolute right-1.5 top-1/2 -translate-y-1/2 rounded p-1.5 text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            >
              {showPassword ? <EyeOff className="h-4 w-4" aria-hidden="true" /> : <Eye className="h-4 w-4" aria-hidden="true" />}
            </button>
          </div>
        </Field>

        <Field label={confirmLabel} htmlFor="confirm" required error={confirmError}>
          <TextInput
            id="confirm"
            name="confirm"
            type={showPassword ? 'text' : 'password'}
            autoComplete="new-password"
            value={confirm}
            invalid={Boolean(confirmError)}
            onChange={(event) => onConfirmChange(event.target.value)}
            spellCheck={false}
          />
        </Field>
      </div>

      {suggested ? (
        <div className="flex flex-wrap items-center gap-2 rounded border border-accent/40 bg-accent/5 px-3 py-2 text-xs text-muted">
          <span className="text-ink">A strong password was generated and filled in.</span>
          <button
            type="button"
            onClick={() => void handleCopy()}
            className="inline-flex items-center gap-1 rounded font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            <Copy className="h-3 w-3" aria-hidden="true" />
            {copied ? 'Copied' : 'Copy'}
          </button>
          <span className="sr-only" aria-live="polite">{copied ? 'Copied to clipboard' : ''}</span>
          <span className="w-full text-[11px] text-muted">Save it in your password manager. It is not stored anywhere else.</span>
        </div>
      ) : null}

      <StrengthIndicator password={password} level={strength.level} label={strength.label} acceptable={isPasswordAcceptable(password)} />

      <div className="rounded border border-line bg-base p-3">
        <p className="text-[11px] font-semibold uppercase tracking-wider text-muted">Password requirements</p>
        <ul className="mt-2 grid gap-1.5 sm:grid-cols-2" aria-live="polite">
          <Requirement met={checks.length} label={`At least ${PASSWORD_MIN_LENGTH} characters`} />
          <Requirement met={checks.classes >= 3} label="Three of: lower, upper, digit, symbol" />
          <Requirement met={checks.lowercase} label="Lowercase letter" />
          <Requirement met={checks.uppercase} label="Uppercase letter" />
          <Requirement met={checks.digit} label="Digit" />
          <Requirement met={checks.symbol} label="Symbol" />
        </ul>
      </div>
    </div>
  )
}

function StrengthIndicator({ password, level, label, acceptable }: { password: string; level: 'weak' | 'fair' | 'strong'; label: string; acceptable: boolean }) {
  const value = !password ? 0 : level === 'strong' ? 3 : acceptable ? 2 : 1
  const tone = level === 'strong' ? 'bg-status-success' : level === 'fair' ? 'bg-status-medium' : 'bg-critical'
  return (
    <div aria-live="polite">
      <div className="mb-1 flex items-center justify-between gap-3">
        <span className="text-[11px] font-semibold uppercase tracking-wider text-muted">Strength</span>
        <span className="text-[11px] text-muted">{label}</span>
      </div>
      <div className="grid grid-cols-3 gap-1" aria-hidden="true">
        {[1, 2, 3].map((bar) => (
          <div key={bar} className={`h-1 rounded-full ${bar <= value ? tone : 'bg-line'}`} />
        ))}
      </div>
    </div>
  )
}

function Requirement({ met, label }: { met: boolean; label: string }) {
  return (
    <li className={`flex items-center gap-1.5 text-[11px] ${met ? 'text-status-success' : 'text-muted'}`}>
      {met ? <Check className="h-3 w-3 shrink-0" aria-hidden="true" /> : <X className="h-3 w-3 shrink-0" aria-hidden="true" />}
      <span>{label}</span>
      <span className="sr-only">{met ? '(met)' : '(not met)'}</span>
    </li>
  )
}
