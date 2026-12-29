import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { Eye, EyeOff, LogIn } from 'lucide-react'
import { z } from 'zod'
import { useAuth } from '../auth/AuthProvider'
import { ApiError } from '../lib/http'
import { Button } from '../components/ui/Button'
import { Checkbox, Field, TextInput } from '../components/ui/Form'
import { AuthCard, FormError } from '../components/layout/AuthCard'
import { useToast } from '../components/ui/Toast'

const schema = z.object({
  email: z.string().trim().min(1, 'Enter your email address.').email('Enter a valid email address.'),
  password: z.string().min(1, 'Enter your password.'),
})

interface Errors {
  email?: string
  password?: string
  form?: string
}

export function LoginPage() {
  const { login, status } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const { toast } = useToast()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  const [showPassword, setShowPassword] = useState(false)
  const [errors, setErrors] = useState<Errors>({})
  const [submitting, setSubmitting] = useState(false)

  const from = (location.state as { from?: string } | null)?.from

  useEffect(() => {
    if (status === 'authenticated') {
      navigate(from ?? '/dashboard', { replace: true })
    }
  }, [status, navigate, from])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setErrors({})

    const parsed = schema.safeParse({ email, password })
    if (!parsed.success) {
      const fieldErrors: Errors = {}
      for (const issue of parsed.error.issues) {
        const key = issue.path[0]
        if (key === 'email' || key === 'password') {
          fieldErrors[key] = issue.message
        }
      }
      setErrors(fieldErrors)
      return
    }

    setSubmitting(true)
    try {
      const user = await login({
        email: parsed.data.email,
        password: parsed.data.password,
        rememberMe,
      })
      toast({ tone: 'success', title: 'Signed in', description: `Welcome back, ${user.name}.` })
      navigate(from ?? '/dashboard', { replace: true })
    } catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 423) {
          setErrors({
            form: 'Account temporarily locked after repeated failed sign-ins. Try again in 15 minutes.',
          })
        } else if (error.status === 429) {
          setErrors({ form: 'Too many sign-in attempts. Wait a minute and try again.' })
        } else if (error.status === 401) {
          setErrors({ form: 'Invalid email or password.' })
        } else if (error.problem?.errors) {
          setErrors({
            email: error.problem.errors.email?.[0],
            password: error.problem.errors.password?.[0],
            form: error.message,
          })
        } else {
          setErrors({ form: error.message })
        }
      } else {
        setErrors({
          form: 'The server could not be reached. Check that the API is running, then try again.',
        })
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <AuthCard
      title="Sign in"
      subtitle="Access your workspaces, cases and review history."
      footer={
        <>
          New to ForensIQ?{' '}
          <Link
            to="/register"
            className="rounded font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            Create an account
          </Link>
        </>
      }
    >
      <form onSubmit={handleSubmit} noValidate className="space-y-4">
        {errors.form ? <FormError>{errors.form}</FormError> : null}

        <Field label="Email" htmlFor="email" required error={errors.email}>
          <TextInput
            id="email"
            name="email"
            type="email"
            autoComplete="email"
            inputMode="email"
            value={email}
            invalid={Boolean(errors.email)}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="you@example.com"
          />
        </Field>

        <Field label="Password" htmlFor="password" required error={errors.password}>
          <div className="relative">
            <TextInput
              id="password"
              name="password"
              type={showPassword ? 'text' : 'password'}
              autoComplete="current-password"
              value={password}
              invalid={Boolean(errors.password)}
              onChange={(event) => setPassword(event.target.value)}
              className="pr-10"
            />
            <button
              type="button"
              onClick={() => setShowPassword((shown) => !shown)}
              aria-label={showPassword ? 'Hide password' : 'Show password'}
              className="absolute right-1.5 top-1/2 -translate-y-1/2 rounded p-1.5 text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            >
              {showPassword ? (
                <EyeOff className="h-4 w-4" aria-hidden="true" />
              ) : (
                <Eye className="h-4 w-4" aria-hidden="true" />
              )}
            </button>
          </div>
        </Field>

        <div className="flex items-center justify-between gap-3">
          <Checkbox
            id="remember-me"
            label="Remember me"
            checked={rememberMe}
            onChange={(event) => setRememberMe(event.target.checked)}
          />
          <Link
            to="/forgot-password"
            className="rounded text-xs font-medium text-accent hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            Forgot password?
          </Link>
        </div>

        <Button
          type="submit"
          variant="primary"
          loading={submitting}
          className="w-full"
          icon={<LogIn className="h-4 w-4" aria-hidden="true" />}
        >
          Sign in
        </Button>
      </form>
    </AuthCard>
  )
}
