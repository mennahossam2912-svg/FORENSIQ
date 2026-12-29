import { useState } from 'react'
import type { FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation, useQuery } from '@tanstack/react-query'
import { ArrowLeft, FolderPlus } from 'lucide-react'
import { casesApi } from '../api/cases'
import { workspacesApi } from '../api/workspaces'
import { ApiError } from '../lib/http'
import { fieldError } from '../lib/problem'
import { PageHeader } from '../components/layout/PageHeader'
import { Button } from '../components/ui/Button'
import { Card } from '../components/ui/Card'
import { Field, Select, TextArea, TextInput } from '../components/ui/Form'
import { ErrorState, Skeleton } from '../components/ui/Feedback'
import { useToast } from '../components/ui/Toast'

interface FormState {
  workspaceId: string
  title: string
  description: string
  caseNumber: string
  priority: string
}

interface Errors {
  workspaceId?: string
  title?: string
  caseNumber?: string
  description?: string
  form?: string
}

const initial: FormState = {
  workspaceId: '',
  title: '',
  description: '',
  caseNumber: '',
  priority: '1',
}

function validate(value: FormState): Errors {
  const next: Errors = {}
  if (!value.workspaceId) next.workspaceId = 'Select a workspace.'
  if (!value.title.trim()) next.title = 'Enter a case title.'
  else if (value.title.trim().length > 200) next.title = 'Title must be 200 characters or fewer.'
  if (value.caseNumber.trim().length > 100) next.caseNumber = 'Reference number must be 100 characters or fewer.'
  if (value.description.trim().length > 4000) next.description = 'Description must be 4000 characters or fewer.'
  return next
}

export function CreateCasePage() {
  const navigate = useNavigate()
  const { toast } = useToast()
  const [form, setForm] = useState<FormState>(initial)
  const [errors, setErrors] = useState<Errors>({})

  const workspaces = useQuery({
    queryKey: ['workspaces', 'create-case'],
    queryFn: () => workspacesApi.list(100),
  })

  // Default to the first workspace during render so the form is immediately actionable.
  const workspaceItems = workspaces.data?.items ?? []
  const firstWorkspaceId = workspaceItems.length > 0 ? String(workspaceItems[0].id) : ''
  const selectedWorkspaceId = form.workspaceId || firstWorkspaceId

  const create = useMutation({
    mutationFn: () =>
      casesApi.create({
        workspaceId: Number(selectedWorkspaceId),
        title: form.title.trim(),
        description: form.description.trim() ? form.description.trim() : null,
        referenceNumber: form.caseNumber.trim() ? form.caseNumber.trim() : null,
        priority: Number(form.priority) as 0 | 1 | 2 | 3,
        tags: [],
        assigneeIds: [],
      }),
    onSuccess: (created) => {
      toast({ tone: 'success', title: 'Case created', description: `Case #${created.case.id} is ready.` })
      navigate(`/cases/${created.case.id}`)
    },
    onError: (error) => {
      if (error instanceof ApiError) {
        setErrors({
          workspaceId: fieldError(error.problem, 'workspaceId'),
          title: fieldError(error.problem, 'title'),
          caseNumber: fieldError(error.problem, 'caseNumber'),
          description: fieldError(error.problem, 'description'),
          form: error.problem?.detail ?? error.message,
        })
      } else {
        setErrors({ form: 'The case could not be created. Check the server and try again.' })
      }
    },
  })

  function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const next = validate({ ...form, workspaceId: selectedWorkspaceId })
    setErrors(next)
    if (Object.keys(next).length > 0) return
    create.mutate()
  }

  function set<K extends keyof FormState>(key: K, value: FormState[K]) {
    setForm((current) => ({ ...current, [key]: value }))
  }

  return (
    <div>
      <PageHeader
        title="Create New Case"
        description="Open a new investigation workspace. You will be recorded as the case owner; investigators can be assigned after creation."
        actions={
          <Button variant="secondary" icon={<ArrowLeft className="h-4 w-4" aria-hidden="true" />} onClick={() => navigate('/cases')}>
            Back to cases
          </Button>
        }
      />

      <div className="mx-auto max-w-4xl space-y-6">
        {workspaces.isError ? (
          <ErrorState
            title="Could not load workspaces"
            message="Workspaces are required to create a case."
            onRetry={() => void workspaces.refetch()}
          />
        ) : workspaces.isLoading ? (
          <Card>
            <div className="space-y-3">
              <Skeleton className="h-4 w-40" />
              <Skeleton className="h-10 w-full" />
              <Skeleton className="h-10 w-full" />
              <Skeleton className="h-24 w-full" />
            </div>
          </Card>
        ) : (workspaces.data?.items.length ?? 0) === 0 ? (
          <Card>
            <p className="text-sm font-medium text-ink">No workspace available</p>
            <p className="mt-1 text-sm text-muted">A case must belong to a workspace. The signed-in account does not have a workspace membership yet.</p>
          </Card>
        ) : (
          <form onSubmit={onSubmit} noValidate className="space-y-6">
            {errors.form ? (
              <div role="alert" className="rounded border border-critical/40 bg-critical/10 px-4 py-3 text-sm text-critical">
                {errors.form}
              </div>
            ) : null}

            <Card>
              <div className="border-b border-line pb-4">
                <p className="text-sm font-semibold text-ink">Case Information</p>
                <p className="mt-1 text-sm text-muted">Provide the core identifiers for this investigation.</p>
              </div>

              <div className="mt-6 grid gap-5">
                <Field label="Case title" htmlFor="title" required error={errors.title} hint="A clear, descriptive name used across the case and reports.">
                  <TextInput
                    id="title"
                    name="title"
                    value={form.title}
                    invalid={Boolean(errors.title)}
                    onChange={(event) => set('title', event.target.value)}
                    placeholder="e.g. Suspicious process activity — FIN-WS-04"
                    maxLength={200}
                    autoComplete="off"
                  />
                </Field>

                <Field
                  label="Case ID / reference number"
                  htmlFor="caseNumber"
                  error={errors.caseNumber}
                  hint="Optional external reference such as a ticket or incident number."
                >
                  <TextInput
                    id="caseNumber"
                    name="caseNumber"
                    value={form.caseNumber}
                    invalid={Boolean(errors.caseNumber)}
                    onChange={(event) => set('caseNumber', event.target.value)}
                    placeholder="e.g. INC-2026-0412"
                    maxLength={100}
                    autoComplete="off"
                  />
                </Field>

                <div className="grid gap-5 md:grid-cols-2">
                  <Field label="Workspace" htmlFor="workspaceId" required error={errors.workspaceId}>
                    <Select
                      id="workspaceId"
                      value={selectedWorkspaceId}
                      invalid={Boolean(errors.workspaceId)}
                      onChange={(event) => set('workspaceId', event.target.value)}
                    >
                      <option value="">Select a workspace</option>
                      {(workspaces.data?.items ?? []).map((workspace) => (
                        <option key={workspace.id} value={workspace.id}>
                          {workspace.name}
                        </option>
                      ))}
                    </Select>
                  </Field>

                  <Field label="Priority" htmlFor="priority" hint="Used for triage ordering. Default is Medium.">
                    <Select id="priority" value={form.priority} onChange={(event) => set('priority', event.target.value)}>
                      <option value="0">Low</option>
                      <option value="1">Medium</option>
                      <option value="2">High</option>
                      <option value="3">Critical</option>
                    </Select>
                  </Field>
                </div>
              </div>
            </Card>

            <Card>
              <div className="border-b border-line pb-4">
                <p className="text-sm font-semibold text-ink">Description</p>
                <p className="mt-1 text-sm text-muted">Summarize the incident, scope, and why this case was opened.</p>
              </div>
              <div className="mt-5">
                <Field label="Summary / description" htmlFor="description" error={errors.description} hint="Optional. Plain text only.">
                  <TextArea
                    id="description"
                    value={form.description}
                    invalid={Boolean(errors.description)}
                    onChange={(event) => set('description', event.target.value)}
                    placeholder="Describe the incident, affected host, and initial observations..."
                    maxLength={4000}
                    rows={7}
                  />
                </Field>
                <p className="mt-2 text-right text-[11px] text-muted">{form.description.length}/4000</p>
              </div>
            </Card>

            <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:items-center sm:justify-end">
              <Button type="button" variant="secondary" onClick={() => navigate('/cases')}>
                Cancel
              </Button>
              <Button
                type="submit"
                variant="primary"
                loading={create.isPending}
                icon={<FolderPlus className="h-4 w-4" aria-hidden="true" />}
              >
                {create.isPending ? 'Creating...' : 'Create Case'}
              </Button>
            </div>
            <p className="text-xs text-muted">Assignments, evidence, and analysis are managed after the case is created.</p>
          </form>
        )}
      </div>
    </div>
  )
}


