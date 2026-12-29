import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { CheckCircle2, LogOut, MailWarning, Palette, UserRound } from 'lucide-react'
import { z } from 'zod'
import { usersApi } from '../api/users'
import { useAuth } from '../auth/AuthProvider'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Field, TextInput } from '../components/ui/Form'
import { ErrorState, Skeleton } from '../components/ui/Feedback'
import { ThemeToggle } from '../components/ui/ThemeToggle'
import { useToast } from '../components/ui/Toast'
import type { UserProfile } from '../types/api'
import { formatDateTime } from '../lib/format'
import { ApiError } from '../lib/http'

const nameSchema = z.string().trim().min(2, 'Name must be at least 2 characters.').max(120, 'Name is too long.')

export function SettingsPage() {
  const { user, logout, restore } = useAuth()
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  const profile = useQuery({
    queryKey: ['profile'],
    queryFn: ({ signal }) => usersApi.getMe(signal),
  })

  const data = profile.data

  async function handleSignOut() {
    await logout()
    navigate('/login', { replace: true })
  }

  return (
    <div>
      <PageHeader
        title="Settings"
        description="Profile, appearance and account details for the signed-in user. Values come from GET /users/me; nothing here is simulated."
      />

      <div className="grid gap-4 lg:grid-cols-[minmax(0,1.2fr)_minmax(0,0.8fr)]">
        <div className="space-y-4">
          <Card>
            <CardHeader
              title="Profile"
              description="Your display name is visible to workspace members on cases and custody entries."
              actions={<UserRound className="h-4 w-4 text-muted" aria-hidden="true" />}
            />
            {profile.isError ? (
              <ErrorState
                title="Could not load profile"
                message={profile.error instanceof Error ? profile.error.message : 'Try again.'}
                onRetry={() => void profile.refetch()}
              />
            ) : profile.isLoading || !data ? (
              <CardBody className="space-y-3">
                <Skeleton className="h-10 w-full" />
                <Skeleton className="h-10 w-40" />
              </CardBody>
            ) : (
              <CardBody>
                <ProfileNameForm
                  key={data.name}
                  profile={data}
                  onSaved={async () => {
                    await queryClient.invalidateQueries({ queryKey: ['profile'] })
                    // Refresh the session user so the top bar shows the new name immediately.
                    await restore()
                  }}
                />
              </CardBody>
            )}
          </Card>

          <Card>
            <CardHeader
              title="Appearance"
              description="Theme is stored per user on this device. Both themes share the same semantic tokens."
              actions={<Palette className="h-4 w-4 text-muted" aria-hidden="true" />}
            />
            <CardBody className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <p className="text-sm font-medium text-ink">Color theme</p>
                <p className="text-xs text-muted">Switch between the dark forensic console and the light review theme.</p>
              </div>
              <div className="w-full sm:w-56">
                <ThemeToggle />
              </div>
            </CardBody>
          </Card>
        </div>

        <div className="space-y-4">
          <Card>
            <CardHeader title="Account" description="Read-only account details from the API." />
            {profile.isLoading || !data ? (
              <CardBody className="space-y-3">
                <Skeleton className="h-4 w-full" />
                <Skeleton className="h-4 w-full" />
                <Skeleton className="h-4 w-2/3" />
              </CardBody>
            ) : (
              <CardBody>
                <dl className="space-y-2.5 text-xs">
                  <div className="flex items-center justify-between gap-3">
                    <dt className="text-muted">Email</dt>
                    <dd className="truncate font-medium text-ink">{data.email}</dd>
                  </div>
                  <div className="flex items-center justify-between gap-3">
                    <dt className="text-muted">Email verified</dt>
                    <dd>
                      {data.isEmailVerified ? (
                        <Badge tone="success">Verified</Badge>
                      ) : (
                        <Badge tone="medium">Pending</Badge>
                      )}
                    </dd>
                  </div>
                  <div className="flex items-center justify-between gap-3">
                    <dt className="text-muted">Member since</dt>
                    <dd className="text-ink">{formatDateTime(data.createdAtUtc)}</dd>
                  </div>
                  <div className="flex items-center justify-between gap-3">
                    <dt className="text-muted">User ID</dt>
                    <dd className="font-mono text-ink">#{data.id}</dd>
                  </div>
                </dl>
                {!data.isEmailVerified ? (
                  <div className="mt-3 flex items-start gap-2 rounded border border-status-medium/50 bg-status-medium/10 px-3 py-2 text-xs text-ink">
                    <MailWarning className="mt-0.5 h-3.5 w-3.5 shrink-0 text-status-medium" aria-hidden="true" />
                    <span>
                      Your email is not verified. Verification links are sent by the backend; in this
                      prototype check the development mail drop or ask an administrator.
                    </span>
                  </div>
                ) : null}
              </CardBody>
            )}
          </Card>

          <Card>
            <CardHeader title="Security" description="Password and session controls." />
            <CardBody className="space-y-3">
              <p className="text-xs leading-relaxed text-muted">
                Password changes use the reset flow: request a reset link from the sign-in page. Access
                tokens last 15 minutes; the refresh session rotates on every use.
              </p>
              <Button variant="secondary" size="sm" onClick={handleSignOut} icon={<LogOut className="h-3.5 w-3.5" aria-hidden="true" />}>
                Sign out
              </Button>
            </CardBody>
          </Card>
        </div>
      </div>

      <p className="mt-4 text-[11px] text-muted">
        Signed in as <span className="font-medium text-ink">{user?.email ?? 'unknown'}</span>. Role and
        workspace memberships are managed by supervisors, not here.
      </p>
    </div>
  )
}

function ProfileNameForm({
  profile,
  onSaved,
}: {
  profile: UserProfile
  onSaved: () => Promise<void>
}) {
  const { toast } = useToast()
  const [name, setName] = useState(profile.name)
  const [nameError, setNameError] = useState<string | undefined>()
  const [justSaved, setJustSaved] = useState(false)

  const save = useMutation({
    mutationFn: (next: string) => usersApi.updateMe(next),
    onSuccess: async () => {
      setJustSaved(true)
      await onSaved()
      toast({ tone: 'success', title: 'Profile updated', description: 'Your display name was saved.' })
    },
    onError: (error) => {
      toast({
        tone: 'error',
        title: 'Could not save profile',
        description: error instanceof ApiError ? error.message : 'Try again.',
      })
    },
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsed = nameSchema.safeParse(name)
    if (!parsed.success) {
      setNameError(parsed.error.issues[0]?.message ?? 'Enter a valid name.')
      return
    }
    setNameError(undefined)
    if (parsed.data === profile.name) {
      toast({ tone: 'info', title: 'No changes', description: 'The name is unchanged.' })
      return
    }
    setJustSaved(false)
    save.mutate(parsed.data)
  }

  return (
    <form onSubmit={submit} className="space-y-4">
      <Field label="Display name" htmlFor="settings-name" required error={nameError}>
        <TextInput
          id="settings-name"
          value={name}
          onChange={(event) => {
            setName(event.target.value)
            setJustSaved(false)
          }}
          maxLength={120}
          autoComplete="name"
        />
      </Field>
      <div className="flex items-center gap-2">
        <Button type="submit" variant="primary" loading={save.isPending} disabled={name.trim() === profile.name}>
          Save changes
        </Button>
        {justSaved ? (
          <span className="inline-flex items-center gap-1 text-xs text-status-success">
            <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" /> Saved
          </span>
        ) : null}
      </div>
    </form>
  )
}
