import { useMemo, useState } from "react"
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { Link, useParams } from "react-router-dom"
import { ArrowLeft, UserMinus, UserPlus } from "lucide-react"
import { casesApi } from "../api/cases"
import { workspacesApi } from "../api/workspaces"
import { ApiError } from "../lib/http"
import { PageHeader } from "../components/layout/PageHeader"
import { Button } from "../components/ui/Button"
import { Badge } from "../components/ui/Badge"
import { Card, CardBody, CardHeader } from "../components/ui/Card"
import { Dialog } from "../components/ui/Dialog"
import { Field, Select } from "../components/ui/Form"
import { EmptyState, ErrorState, InlineNotice, Skeleton } from "../components/ui/Feedback"
import { useToast } from "../components/ui/Toast"
import { caseStatusLabels, caseStatusTones } from "../lib/labels"
import { formatDateTime } from "../lib/format"

export function AssignInvestigatorPage() {
  const params = useParams()
  const caseId = Number(params.caseId)
  const queryClient = useQueryClient()
  const { toast } = useToast()
  const [selectedId, setSelectedId] = useState("")
  const [confirmOpen, setConfirmOpen] = useState(false)

  const detail = useQuery({
    queryKey: ["case", caseId],
    queryFn: ({ signal }) => casesApi.get(caseId, signal),
    enabled: Number.isInteger(caseId) && caseId > 0,
  })

  const members = useQuery({
    queryKey: ["workspace-members", detail.data?.case.workspaceId],
    queryFn: () => workspacesApi.members(detail.data!.case.workspaceId),
    enabled: Boolean(detail.data?.case.workspaceId),
  })

  const history = useQuery({
    queryKey: ["case-history", caseId, "assign"],
    queryFn: () => casesApi.history(caseId, { pageSize: 100 }),
    enabled: Number.isInteger(caseId) && caseId > 0,
  })

  const assign = useMutation({
    mutationFn: (investigatorId: number) => casesApi.assign(caseId, investigatorId),
    onSuccess: async () => {
      setConfirmOpen(false)
      setSelectedId("")
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["case", caseId] }),
        queryClient.invalidateQueries({ queryKey: ["case-history", caseId] }),
        queryClient.invalidateQueries({ queryKey: ["cases"] }),
        queryClient.invalidateQueries({ queryKey: ["dashboard"] }),
      ])
      toast({ tone: "success", title: "Investigator assigned" })
    },
    onError: (error) => {
      toast({
        tone: "error",
        title: "Could not assign investigator",
        description: error instanceof ApiError ? error.message : "Try again.",
      })
    },
  })

  const unassign = useMutation({
    mutationFn: (investigatorId: number) => casesApi.unassign(caseId, investigatorId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ["case", caseId] }),
        queryClient.invalidateQueries({ queryKey: ["case-history", caseId] }),
        queryClient.invalidateQueries({ queryKey: ["cases"] }),
        queryClient.invalidateQueries({ queryKey: ["dashboard"] }),
      ])
      toast({ tone: "success", title: "Assignment removed" })
    },
    onError: (error) => {
      toast({
        tone: "error",
        title: "Could not remove assignment",
        description: error instanceof ApiError ? error.message : "Try again.",
      })
    },
  })

  const availableInvestigators = useMemo(() => {
    const assigned = new Set((detail.data?.case.assignedInvestigators ?? []).map((a) => a.userId))
    return (members.data?.items ?? []).filter((m) => m.isActive && m.role === 1 && !assigned.has(m.userId))
  }, [members.data, detail.data])

  const selectedMember = availableInvestigators.find((m) => String(m.userId) === selectedId)

  if (!Number.isInteger(caseId) || caseId <= 0) {
    return <ErrorState title="Invalid case" message="The case id in the URL is not valid." />
  }

  if (detail.isLoading) {
    return <div className="space-y-4"><Skeleton className="h-8 w-64" /><Skeleton className="h-48 w-full" /></div>
  }

  if (detail.isError || !detail.data) {
    const notFound = detail.error instanceof ApiError && detail.error.status === 404
    return (
      <Card>
        <ErrorState
          title={notFound ? "Case not found" : "Could not load this case"}
          message={notFound ? "This case does not exist or you do not have access to it." : detail.error instanceof Error ? detail.error.message : "Try again."}
          onRetry={notFound ? undefined : () => void detail.refetch()}
        />
      </Card>
    )
  }

  const item = detail.data.case
  const canAssign = detail.data.permissions.canAssign
  const assignmentHistory = (history.data?.items ?? []).filter((e) => e.action === "CaseAssigned")

  return (
    <div>
      <div className="mb-4">
        <Link to={`/cases/${item.id}`} className="inline-flex items-center gap-1.5 rounded text-xs font-medium text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent">
          <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
          Back to case
        </Link>
      </div>

      <PageHeader
        eyebrow={item.caseNumber}
        title="Assign investigator"
        description={<span>Manage who can access <span className="font-medium text-ink">{item.title}</span>. Assignment is a supervisor action and is recorded in the audit log.</span>}
      />

      {!canAssign ? (
        <InlineNotice tone="neutral" title="Read-only">
          You can review current assignments, but only a workspace supervisor can change them.
        </InlineNotice>
      ) : null}

      <div className="mt-4 grid gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
        <Card>
          <CardHeader title="Current assignment" description="Active investigators with read access to this case." />
          <CardBody className="space-y-4">
            <div className="rounded border border-line bg-base p-3">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-muted">Case</p>
              <p className="mt-1 text-sm font-medium text-ink">{item.title}</p>
              <div className="mt-2 flex flex-wrap gap-2">
                <Badge tone={caseStatusTones[item.status]}>{caseStatusLabels[item.status]}</Badge>
                <span className="font-mono text-[10px] text-muted">{item.caseNumber}</span>
              </div>
            </div>

            {item.assignedInvestigators.length === 0 ? (
              <EmptyState title="No investigators assigned" description="Assign an active investigator from this workspace to grant case access." icon={<UserPlus className="h-6 w-6" />} />
            ) : (
              <ul className="space-y-2">
                {item.assignedInvestigators.map((assignee) => (
                  <li key={assignee.userId} className="flex items-center justify-between gap-3 rounded border border-line px-3 py-3">
                    <div>
                      <p className="text-sm font-medium text-ink">{assignee.name}</p>
                      <p className="text-[11px] text-muted">Assigned {formatDateTime(assignee.assignedAtUtc)}</p>
                    </div>
                    {canAssign ? (
                      <Button
                        size="sm"
                        variant="ghost"
                        loading={unassign.isPending && unassign.variables === assignee.userId}
                        onClick={() => unassign.mutate(assignee.userId)}
                        icon={<UserMinus className="h-3.5 w-3.5" aria-hidden="true" />}
                      >
                        Remove
                      </Button>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </CardBody>
        </Card>

        <div className="space-y-4">
          <Card>
            <CardHeader title="Add investigator" description="Only active workspace Investigators can be assigned." />
            <CardBody className="space-y-4">
              {!canAssign ? (
                <p className="text-sm text-muted">Supervisor permission is required to assign investigators.</p>
              ) : members.isLoading ? (
                <Skeleton className="h-20 w-full" />
              ) : members.isError ? (
                <ErrorState title="Could not load members" message="Workspace members could not be loaded." onRetry={() => void members.refetch()} />
              ) : (
                <>
                  <Field label="Investigator" htmlFor="investigator">
                    <Select id="investigator" value={selectedId} onChange={(e) => setSelectedId(e.target.value)} disabled={availableInvestigators.length === 0}>
                      <option value="">{availableInvestigators.length === 0 ? "No available investigators" : "Select an investigator"}</option>
                      {availableInvestigators.map((member) => (
                        <option key={member.userId} value={member.userId}>{member.name} ({member.email})</option>
                      ))}
                    </Select>
                  </Field>

                  {selectedMember ? (
                    <div className="rounded border border-line bg-base p-3 text-xs text-muted">
                      <p className="font-medium text-ink">{selectedMember.name}</p>
                      <p>{selectedMember.email}</p>
                      <p className="mt-1">This investigator will gain read access to the case and its history.</p>
                    </div>
                  ) : null}

                  <div className="flex justify-end">
                    <Button variant="primary" disabled={!selectedId} icon={<UserPlus className="h-4 w-4" aria-hidden="true" />} onClick={() => setConfirmOpen(true)}>
                      Assign investigator
                    </Button>
                  </div>
                </>
              )}
            </CardBody>
          </Card>

          <Card>
            <CardHeader title="Assignment history" description="From the case audit log." />
            <CardBody className="p-0">
              {history.isLoading ? (
                <div className="p-4"><Skeleton className="h-16 w-full" /></div>
              ) : assignmentHistory.length === 0 ? (
                <div className="px-4 py-5 text-sm text-muted">No assignment events recorded yet.</div>
              ) : (
                <ul className="divide-y divide-line/70">
                  {assignmentHistory.map((event) => (
                    <li key={event.id} className="px-4 py-3">
                      <p className="text-sm text-ink"><span className="font-medium">Investigator assigned</span></p>
                      <p className="mt-0.5 text-[11px] text-muted">{event.actorName ?? "System"} · <span className="font-mono">{formatDateTime(event.createdAtUtc)}</span></p>
                    </li>
                  ))}
                </ul>
              )}
            </CardBody>
          </Card>
        </div>
      </div>

      <Dialog
        open={confirmOpen}
        onClose={() => setConfirmOpen(false)}
        title="Confirm assignment"
        description="The selected investigator will gain read access to this case."
        footer={<><Button variant="ghost" onClick={() => setConfirmOpen(false)}>Cancel</Button><Button variant="primary" loading={assign.isPending} onClick={() => selectedId && assign.mutate(Number(selectedId))}>Confirm assignment</Button></>}
      >
        <p className="text-sm text-muted">
          Assign <span className="font-medium text-ink">{selectedMember?.name ?? "this investigator"}</span> to <span className="font-medium text-ink">{item.title}</span>?
        </p>
      </Dialog>
    </div>
  )
}
