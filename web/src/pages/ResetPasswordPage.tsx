import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { ArrowLeft, KeyRound, ShieldCheck } from 'lucide-react'
import { authApi } from '../api/auth'
import { ApiError } from '../lib/http'
import { isPasswordAcceptable, PASSWORD_MIN_LENGTH } from '../lib/password'
import { Button } from '../components/ui/Button'
import { FormError, FormSuccess } from '../components/layout/AuthCard'
import { InlineNotice } from '../components/ui/Feedback'
import { useToast } from '../components/ui/Toast'
import { PasswordFields } from '../components/auth/PasswordFields'

export function ResetPasswordPage() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const navigate = useNavigate()
  const { toast } = useToast()

  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [errors, setErrors] = useState<{ password?: string; confirm?: string; form?: string }>({})
  const [submitting, setSubmitting] = useState(false)
  const [done, setDone] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const next: typeof errors = {}
    if (!isPasswordAcceptable(password)) {
      next.password = `Use ${PASSWORD_MIN_LENGTH}–128 characters and at least three character classes.`
    }
    if (confirm !== password) {
      next.confirm = 'Passwords do not match.'
    }
    setErrors(next)
    if (Object.keys(next).length > 0) {
      return
    }

    setSubmitting(true)
    try {
      await authApi.resetPassword(token, password)
      setDone(true)
      toast({ tone: 'success', title: 'Password reset', description: 'Sign in with the new password.' })
    } catch (error) {
      if (error instanceof ApiError) {
        setErrors({
          form:
            error.status === 429
              ? 'Too many attempts. Wait a minute and try again.'
              : error.message,
        })
      } else {
        setErrors({ form: 'The server could not be reached. Check that the API is running.' })
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="mx-auto flex min-h-[calc(100vh-8rem)] w-full max-w-xl items-center px-4 py-12 sm:px-6">
      <div className="w-full">
        <div className="mb-8 text-center">
          <div className="mx-auto mb-4 flex h-10 w-10 items-center justify-center rounded-full bg-accent/10 text-accent ring-1 ring-accent/30">
            <KeyRound className="h-5 w-5" aria-hidden="true" />
          </div>
          <p className="text-[11px] font-semibold uppercase tracking-[0.24em] text-muted">ForensIQ</p>
          <h1 className="mt-2 text-3xl font-semibold tracking-tight text-ink">
            {done ? 'Password updated' : 'Set a new password'}
          </h1>
          <p className="mx-auto mt-2 max-w-md text-sm leading-6 text-muted">
            {done
              ? 'Your reset token is now invalid. Sign in with your new password.'
              : 'Choose a strong password for your account. The reset token is single-use and expires after one hour.'}
          </p>
        </div>

        <div className="rounded-md border border-line bg-surface p-6 shadow-panel sm:p-8">
          {!token ? (
            <div className="space-y-4">
              <InlineNotice tone="critical" title="Missing reset token">
                Open the link from the reset email, or request a new one. Tokens expire after one hour and can be used once.
              </InlineNotice>
              <div className="text-center">
                <Link
                  to="/forgot-password"
                  className="inline-flex items-center gap-2 rounded text-sm font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                >
                  <ArrowLeft className="h-4 w-4" aria-hidden="true" />
                  Request a reset link
                </Link>
              </div>
            </div>
          ) : done ? (
            <div className="space-y-4">
              <FormSuccess>Password reset. Sign in with the new password.</FormSuccess>
              <Button variant="primary" className="w-full" onClick={() => navigate('/login')}>
                Continue to sign in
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
            </div>
          ) : (
            <form onSubmit={handleSubmit} noValidate className="space-y-5">
              {errors.form ? <FormError>{errors.form}</FormError> : null}

              <PasswordFields
                password={password}
                confirm={confirm}
                onPasswordChange={setPassword}
                onConfirmChange={setConfirm}
                passwordError={errors.password}
                confirmError={errors.confirm}
                passwordLabel="New password"
                confirmLabel="Confirm new password"
              />

              <Button
                type="submit"
                variant="primary"
                loading={submitting}
                className="w-full"
                icon={<KeyRound className="h-4 w-4" aria-hidden="true" />}
              >
                Reset password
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
          Use a password manager and never reuse investigation passwords.
        </p>
      </div>
    </div>
  )
}
