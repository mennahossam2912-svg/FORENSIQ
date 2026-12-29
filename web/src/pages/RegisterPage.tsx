import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { UserPlus } from 'lucide-react'
import { authApi } from '../api/auth'
import { ApiError } from '../lib/http'
import { fieldError } from '../lib/problem'
import { isPasswordAcceptable, PASSWORD_MIN_LENGTH } from '../lib/password'
import { Button } from '../components/ui/Button'
import { Field, TextInput } from '../components/ui/Form'
import { AuthCard, FormError, FormSuccess } from '../components/layout/AuthCard'
import { InlineNotice } from '../components/ui/Feedback'
import { useToast } from '../components/ui/Toast'
import { PasswordFields } from '../components/auth/PasswordFields'

interface Errors {
  name?: string
  email?: string
  password?: string
  confirm?: string
  form?: string
}

export function RegisterPage() {
  const navigate = useNavigate()
  const { toast } = useToast()

  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [errors, setErrors] = useState<Errors>({})
  const [submitting, setSubmitting] = useState(false)
  const [registered, setRegistered] = useState<{ message: string; token: string | null } | null>(
    null,
  )
  const [verifying, setVerifying] = useState(false)

  function validate(): Errors {
    const next: Errors = {}
    if (!name.trim()) {
      next.name = 'Enter your full name.'
    } else if (name.trim().length > 200) {
      next.name = 'Name must be 200 characters or fewer.'
    }

    if (!email.trim()) {
      next.email = 'Enter your email address.'
    } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) {
      next.email = 'Enter a valid email address.'
    }

    if (!password) {
      next.password = 'Choose a password.'
    } else if (!isPasswordAcceptable(password)) {
      next.password = `Use ${PASSWORD_MIN_LENGTH}–128 characters and at least three character classes.`
    }

    if (confirm !== password) {
      next.confirm = 'Passwords do not match.'
    }

    return next
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const next = validate()
    setErrors(next)
    if (Object.keys(next).length > 0) {
      return
    }

    setSubmitting(true)
    try {
      const response = await authApi.register({
        name: name.trim(),
        email: email.trim(),
        password,
      })
      setRegistered({ message: response.message, token: response.verificationToken })
    } catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 429) {
          setErrors({ form: 'Too many registration attempts. Wait a minute and try again.' })
        } else {
          setErrors({
            name: fieldError(error.problem, 'name'),
            email: fieldError(error.problem, 'email'),
            password: fieldError(error.problem, 'password'),
            form: error.problem?.detail ?? error.message,
          })
        }
      } else {
        setErrors({ form: 'The server could not be reached. Check that the API is running.' })
      }
    } finally {
      setSubmitting(false)
    }
  }

  async function handleVerify() {
    if (!registered?.token) {
      return
    }

    setVerifying(true)
    try {
      await authApi.verifyEmail(registered.token)
      toast({ tone: 'success', title: 'Email verified', description: 'You can sign in now.' })
      navigate('/login', { replace: true })
    } catch (error) {
      toast({
        tone: 'error',
        title: 'Could not verify this email',
        description: error instanceof ApiError ? error.message : 'Try again in a moment.',
      })
    } finally {
      setVerifying(false)
    }
  }

  if (registered) {
    return (
      <AuthCard
        title="Account created"
        subtitle="Registration never reveals whether an email is already in use."
        footer={
          <Link
            to="/login"
            className="rounded font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            Go to sign in
          </Link>
        }
      >
        <div className="space-y-4">
          <FormSuccess>{registered.message}</FormSuccess>

          {registered.token ? (
            <InlineNotice tone="neutral" title="Development email delivery">
              <p>
                This environment has no mail provider, so the verification token is returned by the
                API for the prototype flow. It would never be exposed in production.
              </p>
              <p className="mt-2 break-all font-mono text-[10px] text-muted">
                {registered.token}
              </p>
              <div className="mt-3">
                <Button variant="primary" size="sm" loading={verifying} onClick={handleVerify}>
                  Verify this email now
                </Button>
              </div>
            </InlineNotice>
          ) : (
            <p className="text-sm text-muted">
              Check your inbox for the verification link. Sign-in is refused until the email is
              verified.
            </p>
          )}
        </div>
      </AuthCard>
    )
  }

  return (
    <AuthCard
      title="Create an account"
      subtitle="Every account starts with a personal workspace. Supervisors create cases and assign investigators."
      footer={
        <>
          Already registered?{' '}
          <Link
            to="/login"
            className="rounded font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            Sign in
          </Link>
        </>
      }
      wide
    >
      <form onSubmit={handleSubmit} noValidate className="space-y-4">
        {errors.form ? <FormError>{errors.form}</FormError> : null}

        <Field label="Full name" htmlFor="name" required error={errors.name}>
          <TextInput
            id="name"
            name="name"
            autoComplete="name"
            value={name}
            invalid={Boolean(errors.name)}
            onChange={(event) => setName(event.target.value)}
            placeholder="Alex Investigator"
          />
        </Field>

        <Field label="Email" htmlFor="email" required error={errors.email}>
          <TextInput
            id="email"
            name="email"
            type="email"
            autoComplete="email"
            value={email}
            invalid={Boolean(errors.email)}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="you@example.com"
          />
        </Field>

        <PasswordFields
          password={password}
          confirm={confirm}
          onPasswordChange={setPassword}
          onConfirmChange={setConfirm}
          passwordError={errors.password}
          confirmError={errors.confirm}
        />

        <Button
          type="submit"
          variant="primary"
          loading={submitting}
          className="w-full"
          icon={<UserPlus className="h-4 w-4" aria-hidden="true" />}
        >
          Create account
        </Button>
      </form>
    </AuthCard>
  )
}

