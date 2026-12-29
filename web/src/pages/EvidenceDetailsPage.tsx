import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { ArrowLeft, Check, Copy, Download, Play, ShieldCheck, Trash2 } from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { casesApi } from '../api/cases'
import { evidenceApi } from '../api/evidence'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Dialog } from '../components/ui/Dialog'
import { PageHeader } from '../components/layout/PageHeader'
import { EmptyState, ErrorState, InlineNotice, Skeleton } from '../components/ui/Feedback'
import { Pagination } from '../components/ui/Pagination'
import { Table, TableStateRow, Td, Th } from '../components/ui/Table'
import { useToast } from '../components/ui/Toast'
import { formatBytes, formatDateTime, summarizeDetails, truncate } from '../lib/format'
import { ApiError } from '../lib/http'
import {
  analysisRunIsActive,
  analysisRunStatusLabels,
  analysisRunStatusTones,
  custodyActionLabel,
  deletionOutcomeLabels,
  deletionOutcomeTones,
  evidenceStatusDetails,
  evidenceStatusLabels,
  evidenceStatusTones,
  evidenceTypeLabels,
  rawDumpAbsent,
  rawDumpUsable,
} from '../lib/labels'

function detailMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'Try again.'
}

export function EvidenceDetailsPage() {
  const { evidenceId: evidenceIdParam } = useParams()
  const evidenceId = Number(evidenceIdParam)
  const queryClient = useQueryClient()
  const { toast } = useToast()
  const [copied, setCopied] = useState(false)
  const [custodyPage, setCustodyPage] = useState(1)
  const [confirmDeletion, setConfirmDeletion] = useState(false)

  const detail = useQuery({
    queryKey: ['evidence', 'detail', evidenceId],
    queryFn: ({ signal }) => evidenceApi.get(evidenceId, signal),
    enabled: Number.isInteger(evidenceId) && evidenceId > 0,
  })

  const caseId = detail.data?.evidence.caseId
  const caseQuery = useQuery({
    queryKey: ['case', caseId],
    queryFn: ({ signal }) => casesApi.get(caseId!, signal),
    enabled: caseId !== undefined,
  })

  const runs = useQuery({
    queryKey: ['analysis-runs', 'evidence', evidenceId],
    queryFn: ({ signal }) => analysisApi.listRuns(caseId!, { pageSize: 50 }, signal),
    enabled: caseId !== undefined && Number.isInteger(evidenceId) && evidenceId > 0,
    refetchInterval: (query) => {
      const items = (query.state.data?.items ?? []).filter((run) => run.evidenceId === evidenceId)
      return items.some((run) => analysisRunIsActive(run.status)) ? 5000 : false
    },
  })

  const evidenceRuns = (runs.data?.items ?? []).filter((run) => run.evidenceId === evidenceId)

  const startAnalysis = useMutation({
    mutationFn: () => analysisApi.start(evidenceId),
    onSuccess: async (data) => {
      await queryClient.invalidateQueries({ queryKey: ['analysis-runs'] })
      toast({ tone: 'success', title: 'Analysis queued', description: data.message })
    },
    onError: (error) =>
      toast({
        tone: 'error',
        title: 'Could not start analysis',
        description: error instanceof Error ? error.message : 'Try again.',
      }),
  })

  const custody = useQuery({
    queryKey: ['evidence', 'custody', evidenceId, custodyPage],
    queryFn: ({ signal }) => evidenceApi.custody(evidenceId, { page: custodyPage, pageSize: 20 }, signal),
    enabled: Number.isInteger(evidenceId) && evidenceId > 0,
  })

  const verify = useMutation({
    mutationFn: () => evidenceApi.verify(evidenceId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['evidence', 'detail', evidenceId] })
      void queryClient.invalidateQueries({ queryKey: ['evidence', 'list'] })
      toast({ tone: 'success', title: 'Integrity verified', description: 'The raw bytes matched the stored SHA-256.' })
    },
    onError: (error) => toast({ tone: 'error', title: 'Verification failed', description: detailMessage(error) }),
  })

  const deleteRawDump = useMutation({
    mutationFn: () => evidenceApi.deleteRawDump(evidenceId),
    onSuccess: (result) => {
      setConfirmDeletion(false)
      void queryClient.invalidateQueries({ queryKey: ['evidence', 'detail', evidenceId] })
      void queryClient.invalidateQueries({ queryKey: ['evidence', 'list'] })
      toast({
        tone: result.outcome === 1 ? 'success' : 'error',
        title: result.outcome === 1 ? 'Raw dump deletion recorded' : 'Deletion outcome recorded',
        description:
          result.outcome === 1
            ? `Method: ${result.method}. Metadata, hash and custody remain.`
            : deletionOutcomeLabels[result.outcome as 0 | 1 | 2 | 3],
      })
    },
    onError: (error) => toast({ tone: 'error', title: 'Deletion failed', description: detailMessage(error) }),
  })

  async function copyHash() {
    const hash = detail.data?.evidence.integrityHash
    if (!hash) {
      return
    }
    try {
      await navigator.clipboard.writeText(hash)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      toast({ tone: 'error', title: 'Clipboard unavailable', description: 'The hash can be copied manually.' })
    }
  }

  async function download() {
    try {
      const blob = await evidenceApi.download(evidenceId)
      const url = URL.createObjectURL(blob)
      const anchor = document.createElement('a')
      anchor.href = url
      anchor.download = detail.data?.evidence.fileName ?? `evidence-${evidenceId}`
      document.body.append(anchor)
      anchor.click()
      anchor.remove()
      URL.revokeObjectURL(url)
    } catch (error) {
      toast({ tone: 'error', title: 'Download failed', description: detailMessage(error) })
    }
  }

  if (!Number.isInteger(evidenceId) || evidenceId <= 0) {
    return <ErrorState title="Invalid evidence id" message="Open evidence from the evidence library." />
  }

  if (detail.isError) {
    const notFound = detail.error instanceof ApiError && detail.error.isNotFound
    return (
      <div>
        <PageHeader title="Evidence details" />
        <ErrorState
          title={notFound ? 'Evidence not found' : 'Could not load evidence'}
          message={notFound ? 'It does not exist or is outside your case scope.' : detailMessage(detail.error)}
          onRetry={() => void detail.refetch()}
        />
      </div>
    )
  }

  if (detail.isLoading || !detail.data) {
    return (
      <div>
        <PageHeader title="Evidence details" />
        <Card><CardBody className="space-y-3"><Skeleton className="h-6 w-72" /><Skeleton className="h-24 w-full" /></CardBody></Card>
      </div>
    )
  }

  const { evidence, uploadSession } = detail.data
  const outcome = evidence.rawDumpDeletionOutcome as 0 | 1 | 2 | 3
  const gone = rawDumpAbsent(outcome, evidence.rawDumpAvailable)
  const usable = rawDumpUsable(outcome, evidence.rawDumpAvailable)
  const caseLabel = caseQuery.data?.case.caseNumber ?? `Case #${evidence.caseId}`

  return (
    <div>
      <PageHeader
        title="Evidence Details"
        description={`${caseLabel} · ${evidenceTypeLabels[evidence.evidenceType]} · ${formatBytes(evidence.sizeBytes)}`}
        actions={
          <Link to="/evidence">
            <Button variant="secondary" icon={<ArrowLeft className="h-4 w-4" aria-hidden="true" />}>
              Return to evidence
            </Button>
          </Link>
        }
      />

      <div className="grid gap-4 lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        <div className="space-y-4">
          <Card>
            <CardHeader
              title={<span className="font-mono">{evidence.fileName}</span>}
              description={`EVO-${evidence.id} · uploaded by ${evidence.uploadedByName || 'unknown user'} at ${formatDateTime(evidence.uploadedAtUtc)}`}
              actions={
                <Badge tone={evidenceStatusTones[evidence.evidenceStatus]}>
                  {evidenceStatusLabels[evidence.evidenceStatus]}
                </Badge>
              }
            />
            <CardBody className="space-y-4">
              <div>
                <p className="text-xs font-semibold text-muted">Original SHA-256</p>
                {evidence.integrityHash ? (
                  <div className="mt-1 flex flex-wrap items-start justify-between gap-3">
                    <code
                      className="min-w-0 max-w-full break-all font-mono text-xs text-ink"
                      data-testid="evidence-sha256"
                      title={evidence.integrityHash}
                    >
                      {evidence.integrityHash}
                    </code>
                    <Button
                      size="sm"
                      icon={copied ? <Check className="h-3.5 w-3.5" aria-hidden="true" /> : <Copy className="h-3.5 w-3.5" aria-hidden="true" />}
                      onClick={() => void copyHash()}
                    >
                      {copied ? 'Copied' : 'Copy hash'}
                    </Button>
                  </div>
                ) : (
                  <p className="mt-1 font-mono text-xs text-muted">No hash recorded — upload did not complete.</p>
                )}
                <p className="mt-1 text-[10px] text-muted">
                  {evidence.hashAlgorithm} · {evidence.verifiedAtUtc ? `verified ${formatDateTime(evidence.verifiedAtUtc)}` : 'verification not recorded'}
                </p>
              </div>

              <div>
                <p className="text-xs font-semibold text-muted">Description</p>
                <pre className="mt-1 max-h-48 overflow-auto whitespace-pre-wrap break-words rounded border border-line bg-base p-3 font-mono text-xs text-ink">
                  {evidence.description?.trim() || 'No description was recorded.'}
                </pre>
              </div>

              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <p className="text-[10px] uppercase tracking-wide text-muted">Processing status</p>
                  <p className="mt-0.5 text-sm text-ink">{evidenceStatusLabels[evidence.evidenceStatus]}</p>
                  <p className="mt-0.5 text-xs text-muted">{evidenceStatusDetails[evidence.evidenceStatus]}</p>
                </div>
                <div>
                  <p className="text-[10px] uppercase tracking-wide text-muted">Upload session</p>
                  <p className="mt-0.5 font-mono text-xs text-ink">
                    {uploadSession ? `Session ${uploadSession.id} · ${uploadSession.receivedChunks.length}/${uploadSession.totalChunks} chunks` : 'No session retained'}
                  </p>
                  <p className="mt-0.5 text-xs text-muted">
                    {uploadSession?.failureReason ?? 'Progress values come from the server, not a local counter.'}
                  </p>
                </div>
              </div>
            </CardBody>
          </Card>

          <Card>
            <CardHeader title="Raw dump lifecycle" description="Metadata, hashes and custody survive; the original bytes do not remain after a successful deletion." />
            <CardBody className="space-y-3">
              <div className="flex flex-wrap items-center gap-2">
                <Badge tone={deletionOutcomeTones[outcome]}>{deletionOutcomeLabels[outcome]}</Badge>
                {gone ? <Badge tone="neutral">Original bytes are not available</Badge> : null}
              </div>
              {outcome === 1 ? (
                <p className="text-sm text-ink">
                  Deleted {formatDateTime(evidence.rawDumpDeletedAtUtc)} using{' '}
                  <span className="font-mono">{evidence.rawDumpDeletionMethod ?? 'unknown method'}</span>.
                  {evidence.rawDumpDeletionVerification ? ` Verification: ${evidence.rawDumpDeletionVerification}` : ''}
                </p>
              ) : outcome === 2 || outcome === 3 ? (
                <InlineNotice tone="critical" title={deletionOutcomeLabels[outcome]}>
                  Verification: {evidence.rawDumpDeletionVerification ?? 'not available'}. The file may still exist;
                  download and verification are disabled until the backend records a successful outcome or no bytes.
                </InlineNotice>
              ) : usable ? (
                <p className="text-sm text-ink">The raw memory image is still stored and can be downloaded or re-verified.</p>
              ) : (
                <p className="text-sm text-ink">No raw bytes are currently available. The metadata and hash are retained.</p>
              )}
              <p className="text-xs text-muted">
                Limitation: no secure overwrite is claimed on SSD, cloud, COW, virtualised storage,
                snapshots, replicas or backups.
              </p>
              {gone ? (
                <InlineNotice tone="accent" title="New analysis needs a fresh upload">
                  A new upload is required because the raw dump is deleted after processing. Retained
                  outputs remain available for downstream review.
                </InlineNotice>
              ) : null}
              <div className="flex flex-wrap gap-2 pt-1">
                <Button
                  size="sm"
                  variant="secondary"
                  icon={<ShieldCheck className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => verify.mutate()}
                  disabled={!usable || verify.isPending}
                  loading={verify.isPending}
                >
                  Re-verify hash
                </Button>
                <Button
                  size="sm"
                  variant="secondary"
                  icon={<Download className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => void download()}
                  disabled={!usable}
                >
                  Download raw dump
                </Button>
                <Button
                  size="sm"
                  variant="destructive"
                  icon={<Trash2 className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => setConfirmDeletion(true)}
                  disabled={gone || deleteRawDump.isPending}
                >
                  Delete raw dump
                </Button>
              </div>
            </CardBody>
          </Card>

          <Card>
            <CardHeader title="Activity — chain of custody" description="Append-only, newest first. Details are server-generated JSON rendered as text." />
            {custody.isError ? (
              <ErrorState title="Could not load custody log" message={detailMessage(custody.error)} onRetry={() => void custody.refetch()} />
            ) : (
              <>
                <Table minWidth="min-w-[760px]" label="Evidence custody log">
                  <thead>
                    <tr>
                      <Th>Action</Th>
                      <Th>Actor</Th>
                      <Th>Evidence hash</Th>
                      <Th>Details</Th>
                      <Th>Time (UTC)</Th>
                    </tr>
                  </thead>
                  <tbody>
                    {custody.isLoading ? (
                      Array.from({ length: 4 }).map((_, index) => (
                        <tr key={index}>
                          {Array.from({ length: 5 }).map((__, cell) => (
                            <Td key={cell}><Skeleton className="h-4 w-full" /></Td>
                          ))}
                        </tr>
                      ))
                    ) : (custody.data?.items ?? []).length === 0 ? (
                      <TableStateRow colSpan={5}><EmptyState title="No custody entries" description="The API returned no entries for this evidence." /></TableStateRow>
                    ) : (
                      (custody.data?.items ?? []).map((entry) => (
                        <tr key={entry.id}>
                          <Td><Badge tone="outline">{custodyActionLabel(entry.custodyAction)}</Badge></Td>
                          <Td className="text-xs text-ink">{entry.performedByName ?? 'System'}</Td>
                          <Td className="font-mono text-[10px] text-muted">{entry.evidenceHash ? truncate(entry.evidenceHash, 14) : '—'}</Td>
                          <Td className="max-w-[280px] font-mono text-[10px] text-muted" title={entry.details ?? ''}>
                            {summarizeDetails(entry.details) ?? '—'}
                          </Td>
                          <Td className="text-xs text-muted">{formatDateTime(entry.createdAtUtc)}</Td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </Table>
                <Pagination
                  page={custody.data?.page ?? custodyPage}
                  totalPages={custody.data?.totalPages ?? 1}
                  totalCount={custody.data?.totalCount ?? 0}
                  onPageChange={setCustodyPage}
                />
              </>
            )}
          </Card>
        </div>

        <div className="space-y-4">
          <Card>
            <CardHeader title="Metadata" description="Values read from the evidence API." />
            <CardBody>
              <dl className="space-y-2 text-xs">
                <div className="flex justify-between gap-3"><dt className="text-muted">Evidence ID</dt><dd className="font-mono text-ink">EVO-{evidence.id}</dd></div>
                <div className="flex justify-between gap-3"><dt className="text-muted">Case</dt><dd className="text-right text-ink">{caseLabel}</dd></div>
                <div className="flex justify-between gap-3"><dt className="text-muted">Type</dt><dd className="text-ink">{evidenceTypeLabels[evidence.evidenceType]}</dd></div>
                <div className="flex justify-between gap-3"><dt className="text-muted">Size</dt><dd className="font-mono text-ink">{formatBytes(evidence.sizeBytes)}</dd></div>
                <div className="flex justify-between gap-3"><dt className="text-muted">Uploaded by</dt><dd className="text-right text-ink">{evidence.uploadedByName || 'Unknown'}</dd></div>
                <div className="flex justify-between gap-3"><dt className="text-muted">Uploaded at</dt><dd className="text-right text-ink">{formatDateTime(evidence.uploadedAtUtc)}</dd></div>
                <div className="flex justify-between gap-3"><dt className="text-muted">Last updated</dt><dd className="text-right text-ink">{formatDateTime(evidence.updatedAtUtc)}</dd></div>
              </dl>
            </CardBody>
          </Card>

          <Card>
            <CardHeader
              title="Analysis"
              description="Volatility pipeline runs for this evidence. Statuses are live backend state."
            />
            <CardBody className="space-y-3">
              {gone ? (
                <InlineNotice tone="accent" title="A new upload is required because the raw dump is deleted after processing">
                  Downstream retries use retained outputs; a new Volatility run needs fresh bytes.
                </InlineNotice>
              ) : (
                <p className="text-xs text-muted">
                  Analysis runs the configured Volatility pipeline against the retained raw dump.
                  Results, artifacts and advisory findings appear on the run page.
                </p>
              )}
              <div className="flex flex-wrap gap-2">
                <Button
                  size="sm"
                  variant="primary"
                  icon={<Play className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => startAnalysis.mutate()}
                  disabled={gone || !usable || startAnalysis.isPending}
                  loading={startAnalysis.isPending}
                  title={gone ? 'Raw dump deleted — upload again to re-run analysis' : usable ? 'Start a new analysis run' : 'Raw bytes are not available'}
                >
                  Start Analysis
                </Button>
                {evidenceRuns[0] ? (
                  <Link to={`/analysis-runs/${evidenceRuns[0].analysisRunId}`}>
                    <Button size="sm" variant="secondary">View latest run</Button>
                  </Link>
                ) : null}
              </div>
              <div className="space-y-2 border-t border-line pt-3">
                <p className="text-[10px] uppercase tracking-wide text-muted">Analysis runs</p>
                {runs.isLoading ? (
                  <Skeleton className="h-9 w-full" />
                ) : runs.isError ? (
                  <InlineNotice tone="neutral">Could not load analysis runs. {runs.error instanceof Error ? runs.error.message : ''}</InlineNotice>
                ) : evidenceRuns.length === 0 ? (
                  <p className="text-xs text-muted">No analysis runs for this evidence yet.</p>
                ) : (
                  <ul className="space-y-1.5">
                    {evidenceRuns.slice(0, 5).map((run) => (
                      <li key={run.analysisRunId} className="flex items-center justify-between gap-2 text-xs">
                        <Link
                          to={`/analysis-runs/${run.analysisRunId}`}
                          className="rounded font-mono text-ink hover:text-accent focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        >
                          RUN-{run.analysisRunId}
                        </Link>
                        <span className="flex items-center gap-2">
                          <Badge tone={analysisRunStatusTones[run.status]}>{analysisRunStatusLabels[run.status]}</Badge>
                          {run.aiBlendedScore !== null ? (
                            <span className="font-mono text-[10px] text-muted">{run.aiBlendedScore}/100</span>
                          ) : null}
                        </span>
                      </li>
                    ))}
                  </ul>
                )}
                <p className="text-[10px] uppercase tracking-wide text-muted pt-2">Extracted artifacts</p>
                <p className="text-xs text-muted">Artifacts appear on the analysis run results page after normalization.</p>
                <p className="text-[10px] uppercase tracking-wide text-muted pt-2">Related findings</p>
                <p className="text-xs text-muted">Advisory findings are listed on the run results and the Findings page.</p>
              </div>
            </CardBody>
          </Card>
        </div>
      </div>

      <Dialog
        open={confirmDeletion}
        onClose={() => setConfirmDeletion(false)}
        title="Delete the raw memory image?"
        description="Metadata, SHA-256 and custody records remain. This is separate from soft-deleting the evidence row."
        footer={
          <>
            <Button onClick={() => setConfirmDeletion(false)}>Cancel</Button>
            <Button
              variant="destructive"
              loading={deleteRawDump.isPending}
              onClick={() => deleteRawDump.mutate()}
            >
              Delete raw dump
            </Button>
          </>
        }
      >
        <p className="text-sm text-ink">
          The API will record the real outcome, method and verification. No secure overwrite is
          claimed; on SSD, cloud, COW or virtualised storage the bytes may persist in snapshots or
          replicas.
        </p>
      </Dialog>
    </div>
  )
}
