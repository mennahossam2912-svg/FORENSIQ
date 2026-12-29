import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ArrowLeft, Mail, ShieldCheck } from 'lucide-react'
import { authApi } from '../api/auth'
import { ApiError } from '../lib/http'
import { Button } from '../components/ui/Button'
import { Field, TextInput } from '../components/ui/Form'
import { FormError } from '../components/layout/AuthCard'
import { InlineNotice } from '../components/ui/Feedback'

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [result, setResult] = useState<{ message: string; token: string | null } | null>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!email.trim()) {
      setError('Enter the email address you registered with.')
      return
    }

    setError(null)
    setSubmitting(true)
    try {
      const response = await authApi.forgotPassword(email.trim())
      setResult({ message: response.message, token: response.resetToken })
    } catch (err) {
      if (err instanceof ApiError && err.status === 429) {
        setError('Too many requests. Wait a minute and try again.')
      } else if (err instanceof ApiError) {
        setError(err.message)
      } else {
        setError('The server could not be reached. Check that the API is running.')
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="mx-auto flex min-h-[calc(100vh-8rem)] w-full max-w-lg items-center px-4 py-12 sm:px-6">
      <div className="w-full">
        <div className="mb-8 text-center">
          <div className="mx-auto mb-4 flex h-10 w-10 items-center justify-center rounded-full bg-accent/10 text-accent ring-1 ring-accent/30">
            <Mail className="h-5 w-5" aria-hidden="true" />
          </div>
          <p className="text-[11px] font-semibold uppercase tracking-[0.24em] text-muted">ForensIQ</p>
          <h1 className="mt-2 text-3xl font-semibold tracking-tight text-ink">Forgot Password?</h1>
          <p className="mx-auto mt-2 max-w-sm text-sm leading-6 text-muted">
            No worries, we&apos;ll send you reset instructions.
          </p>
        </div>

        <div className="rounded-md border border-line bg-surface p-6 shadow-panel sm:p-8">
          {result ? (
            <div className="space-y-4">
              <InlineNotice tone="accent" title="Request received">
                {result.message}
              </InlineNotice>

              {result.token ? (
                <InlineNotice tone="neutral" title="Development reset link">
                  <p>
                    This environment has no mail provider, so the reset token is returned by the API
                    for the prototype flow. It would never be exposed in production.
                  </p>
                  <p className="mt-2 break-all font-mono text-[10px] text-muted">{result.token}</p>
                  <p className="mt-3">
                    <Link
                      to={`/reset-password?token=${encodeURIComponent(result.token)}`}
                      className="rounded font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                    >
                      Open the reset form
                    </Link>
                  </p>
                </InlineNotice>
              ) : (
                <p className="text-sm text-muted">
                  If an account exists for that address, the reset link arrives shortly. The link
                  expires after one hour.
                </p>
              )}

              <div className="text-center">
                <Link
                  to="/login"
                  className="inline-flex items-center gap-2 rounded text-sm font-medium text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                >
                  <ArrowLeft className="h-4 w-4" aria-hidden="true" />
                  Back to Login
                </Link>
              </div>
            </div>
          ) : (
            <form onSubmit={handleSubmit} noValidate className="space-y-5">
              {error ? <FormError>{error}</FormError> : null}

              <Field label="Email" htmlFor="email" required>
                <TextInput
                  id="email"
                  name="email"
                  type="email"
                  autoComplete="email"
                  value={email}
                  invalid={Boolean(error)}
                  onChange={(event) => setEmail(event.target.value)}
                  placeholder="Enter your email address"
                />
              </Field>

              <Button type="submit" variant="primary" loading={submitting} className="w-full">
                Send reset link
              </Button>

              <div className="text-center">
                <Link
                  to="/login"
                  className="inline-flex items-center gap-2 rounded text-sm font-medium text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                >
                  <ArrowLeft className="h-4 w-4" aria-hidden="true" />
                  Back to Login
                </Link>
              </div>
            </form>
          )}
        </div>

        <p className="mt-6 flex items-center justify-center gap-2 text-[11px] text-muted">
          <ShieldCheck className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
          Trouble signing in? Contact your workspace administrator.
        </p>
      </div>
    </div>
  )
}
