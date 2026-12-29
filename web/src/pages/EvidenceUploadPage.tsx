import { useMemo, useRef, useState, useSyncExternalStore } from 'react'
import type { ChangeEvent, DragEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Check, Copy, FileUp, RotateCcw, UploadCloud } from 'lucide-react'
import { casesApi } from '../api/cases'
import { evidenceApi } from '../api/evidence'
import { ApiError } from '../lib/http'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Field, TextArea, TextInput } from '../components/ui/Form'
import { ErrorState, InlineNotice } from '../components/ui/Feedback'
import { Stepper, type StepItem } from '../components/ui/Stepper'
import { useToast } from '../components/ui/Toast'
import { formatBytes, formatDateTime } from '../lib/format'
import {
  calculateChunks,
  clearUploadState,
  expectedChunkSize,
  getUploadPolicy,
  loadUploadStates,
  nextChunkIndex,
  saveUploadState,
  uploadKey,
  validateEvidenceFile,
  type ResumableUploadState,
} from '../lib/evidenceUpload'
import type { EvidenceSummary, UploadSession } from '../types/api'

type PageUploadPhase = 'waiting' | 'uploading' | 'uploaded' | 'failed'

function subscribeOnline(listener: () => void): () => void {
  window.addEventListener('online', listener)
  window.addEventListener('offline', listener)
  return () => {
    window.removeEventListener('online', listener)
    window.removeEventListener('offline', listener)
  }
}

function onlineSnapshot(): boolean {
  return navigator.onLine
}

function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message
  }
  return error instanceof Error ? error.message : 'The upload could not be completed.'
}

export function EvidenceUploadPage() {
  const [params] = useSearchParams()
  const { toast } = useToast()
  const policy = useMemo(() => getUploadPolicy(), [])
  const [resumeState, setResumeState] = useState<ResumableUploadState | null>(
    () => loadUploadStates()[0] ?? null,
  )
  const [caseId, setCaseId] = useState(params.get('caseId') ?? '')
  const [hostname, setHostname] = useState('')
  const [description, setDescription] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [validationErrors, setValidationErrors] = useState<Record<string, string>>({})
  const [phase, setPhase] = useState<PageUploadPhase>('waiting')
  const [session, setSession] = useState<UploadSession | null>(null)
  const [evidence, setEvidence] = useState<EvidenceSummary | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [copied, setCopied] = useState(false)
  const fileInputRef = useRef<HTMLInputElement>(null)
  const abortRef = useRef<AbortController | null>(null)
  const sessionRef = useRef<UploadSession | null>(null)
  const online = useSyncExternalStore(subscribeOnline, onlineSnapshot, () => true)

  const cases = useQuery({
    queryKey: ['evidence', 'case-options'],
    queryFn: ({ signal }) => casesApi.list({ pageSize: 100 }, signal),
  })
  const firstCaseId = cases.data?.items[0]?.id.toString() ?? ''
  const selectedCaseId = caseId || firstCaseId || (resumeState ? String(resumeState.caseId) : '')

  const steps: StepItem[] = ['Waiting', 'Uploading', 'Uploaded', 'Failed'].map((label, index) => {
    const activeIndex = phase === 'waiting' ? 0 : phase === 'uploading' ? 1 : phase === 'uploaded' ? 2 : 3
    return {
      id: label.toLowerCase(),
      label,
      state: index < activeIndex ? 'complete' : index === activeIndex ? 'current' : 'upcoming',
    }
  })

  function updateSession(next: UploadSession | null) {
    sessionRef.current = next
    setSession(next)
  }

  function persistUpload(
    active: UploadSession,
    nextPhase: 'uploading' | 'failed' | 'completed',
    detail: string | null,
    selectedFile: File,
  ) {
    if (!selectedCaseId) {
      return
    }
    const state: ResumableUploadState = {
      key: uploadKey(Number(selectedCaseId), selectedFile.name, selectedFile.size),
      caseId: Number(selectedCaseId),
      fileName: selectedFile.name,
      sizeBytes: selectedFile.size,
      chunkSizeBytes: active.chunkSizeBytes,
      totalChunks: active.totalChunks,
      sessionId: active.id,
      evidenceId: active.evidenceId,
      expiresAtUtc: active.expiresAtUtc,
      receivedBytes: active.receivedBytes,
      receivedChunks: active.receivedChunks,
      phase: nextPhase,
      lastError: detail,
    }
    saveUploadState(state)
    setResumeState(state)
  }

  function composeDescription(): string {
    const parts = [hostname.trim() ? `Source hostname: ${hostname.trim()}` : '', description.trim()]
    return parts.filter(Boolean).join('\n')
  }

  function validateForm(): Record<string, string> {
    const next: Record<string, string> = {}
    if (!selectedCaseId) {
      next.caseId = 'Select a case.'
    }
    if (!file) {
      next.file = 'Select a memory image.'
    } else {
      const fileError = validateEvidenceFile(file, policy)
      if (fileError) {
        next.file = fileError
      }
    }
    if (composeDescription().length > 1000) {
      next.description = 'Keep the hostname and description under 1000 characters combined.'
    }
    return next
  }

  function chooseFile(next: File | null) {
    setFile(next)
    setError(null)
    setValidationErrors({})
  }

  function onDrop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault()
    chooseFile(event.dataTransfer.files[0] ?? null)
  }

  function onFileChange(event: ChangeEvent<HTMLInputElement>) {
    chooseFile(event.target.files?.[0] ?? null)
  }

  async function finishUpload(active: UploadSession) {
    const completed = await evidenceApi.completeUpload(active.id)
    updateSession(completed.session)
    setEvidence(completed.evidence)
    setPhase('uploaded')
    if (file && selectedCaseId) {
      clearUploadState(uploadKey(Number(selectedCaseId), file.name, file.size))
    }
    setResumeState(null)
    setError(null)
    toast({
      tone: 'success',
      title: 'Upload complete',
      description: 'SHA-256 was computed by the server and recorded in the custody log.',
    })
  }

  async function sendChunks(selectedFile: File, started: UploadSession, controller: AbortController) {
    let active = started
    updateSession(active)
    persistUpload(active, 'uploading', null, selectedFile)

    while (active.status !== 3) {
      if (!navigator.onLine) {
        throw new Error('Connection lost before the next chunk. Select the same file and resume.')
      }
      if (active.status === 4 || active.status === 5 || active.status === 6) {
        throw new Error(active.failureReason ?? 'The server closed this upload session.')
      }

      const nextIndex = nextChunkIndex(active.receivedChunks)
      if (nextIndex >= active.totalChunks) {
        break
      }

      const chunkSize = expectedChunkSize(
        active.totalBytes,
        active.chunkSizeBytes,
        nextIndex,
        active.totalChunks,
      )
      const chunk = selectedFile.slice(
        nextIndex * active.chunkSizeBytes,
        nextIndex * active.chunkSizeBytes + chunkSize,
      )

      try {
        const updated = await evidenceApi.uploadChunk(active.id, nextIndex, chunk, controller.signal)
        active = updated
      } catch (chunkError) {
        const recoverable =
          chunkError instanceof ApiError &&
          (chunkError.status === 409 || chunkError.status === 422)
        if (!recoverable) {
          throw chunkError
        }
        // The server is authoritative about accepted chunks. Re-read it after a conflict before retrying.
        const refreshed = await evidenceApi.getSession(active.id)
        active = refreshed
        if (nextChunkIndex(refreshed.receivedChunks) === nextIndex) {
          throw chunkError
        }
      }

      updateSession(active)
      persistUpload(active, 'uploading', null, selectedFile)
    }

    await finishUpload(active)
  }

  function handleFailure(failure: unknown) {
    const detail = errorMessage(failure)
    const active = sessionRef.current
    setPhase('failed')
    setError(detail)
    if (active && file) {
      persistUpload(active, 'failed', detail, file)
    }
    toast({ tone: 'error', title: 'Upload failed', description: detail })
  }

  function startUpload() {
    const nextErrors = validateForm()
    setValidationErrors(nextErrors)
    if (Object.keys(nextErrors).length > 0 || !file || !selectedCaseId) {
      return
    }

    const controller = new AbortController()
    abortRef.current = controller
    setPhase('uploading')
    setError(null)
    setEvidence(null)

    void (async () => {
      try {
        const started = await evidenceApi.startUpload(Number(selectedCaseId), {
          fileName: file.name,
          description: composeDescription() || null,
          sizeBytes: file.size,
          chunkSizeBytes: policy.chunkSizeBytes,
          totalChunks: calculateChunks(file.size, policy.chunkSizeBytes),
          evidenceType: 0,
        })
        await sendChunks(file, started.session, controller)
      } catch (failure) {
        handleFailure(failure)
      } finally {
        abortRef.current = null
      }
    })()
  }

  function resumeUpload() {
    if (!resumeState) {
      return
    }
    if (!file || file.name !== resumeState.fileName || file.size !== resumeState.sizeBytes) {
      setError(`Select the same file (${resumeState.fileName}) to resume this server session.`)
      setPhase('failed')
      return
    }
    if (Number(selectedCaseId) !== resumeState.caseId) {
      setError(`Select case ${resumeState.caseId} to resume this upload.`)
      setPhase('failed')
      return
    }
    if (!navigator.onLine) {
      setError('You are offline. Reconnect, select the same file, and resume again.')
      setPhase('failed')
      return
    }

    const controller = new AbortController()
    abortRef.current = controller
    setPhase('uploading')
    setError(null)

    void (async () => {
      try {
        const active = await evidenceApi.getSession(resumeState.sessionId)
        if (active.status === 3) {
          await finishUpload(active)
          return
        }
        await sendChunks(file, active, controller)
      } catch (failure) {
        handleFailure(failure)
      } finally {
        abortRef.current = null
      }
    })()
  }

  async function cancelUpload() {
    abortRef.current?.abort()
    const active = sessionRef.current
    if (active && (active.status === 0 || active.status === 1 || active.status === 2)) {
      try {
        updateSession(await evidenceApi.abortUpload(active.id))
      } catch (failure) {
        toast({ tone: 'error', title: 'Could not abort session', description: errorMessage(failure) })
      }
    }
    if (resumeState) {
      clearUploadState(resumeState.key)
    }
    setResumeState(null)
    updateSession(null)
    setEvidence(null)
    setFile(null)
    setPhase('waiting')
    setError(null)
  }

  async function copyHash() {
    if (!evidence?.integrityHash) {
      return
    }
    try {
      await navigator.clipboard.writeText(evidence.integrityHash)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      setCopied(false)
      toast({
        tone: 'error',
        title: 'Clipboard unavailable',
        description: 'The hash is shown below and can be copied manually.',
      })
    }
  }

  const receivedBytes = session?.receivedBytes ?? resumeState?.receivedBytes ?? 0
  const totalBytes = session?.totalBytes ?? resumeState?.sizeBytes ?? 0
  const receivedChunks = session?.receivedChunks ?? resumeState?.receivedChunks ?? []
  const totalChunks = session?.totalChunks ?? resumeState?.totalChunks ?? 0
  const percent = totalBytes > 0 ? Math.min(100, Math.round((receivedBytes / totalBytes) * 100)) : 0

  return (
    <div>
      <PageHeader
        title="Upload Forensic Evidence"
        description="Manual memory-dump intake. Acquire the dump on the target host, then upload it here. SHA-256 is computed by the server after all chunks are accepted."
        actions={
          <Link to="/evidence">
            <Button variant="secondary">Back to evidence</Button>
          </Link>
        }
      />

      <Card className="mb-4">
        <CardHeader
          title="Upload progress"
          description="Progress is derived from chunks the server has accepted, never from a local timer."
        />
        <CardBody>
          <Stepper steps={steps} label="Upload state" />
          {session || resumeState ? (
            <div className="mt-4" data-testid="upload-progress">
              <div className="mb-1 flex justify-between text-xs text-muted">
                <span>
                  {formatBytes(receivedBytes)} of {formatBytes(totalBytes)} ·{' '}
                  {receivedChunks.length}/{totalChunks} chunks
                </span>
                <span className="font-mono">{percent}%</span>
              </div>
              <div className="h-2 overflow-hidden rounded-sm bg-surface-2">
                <div
                  className="h-full bg-accent transition-[width]"
                  style={{ width: `${percent}%` }}
                  role="progressbar"
                  aria-label="Server-accepted upload progress"
                  aria-valuenow={percent}
                  aria-valuemin={0}
                  aria-valuemax={100}
                />
              </div>
              <p className="mt-2 font-mono text-[10px] text-muted">
                Session {session?.id ?? resumeState?.sessionId} · evidence EVO-
                {session?.evidenceId ?? resumeState?.evidenceId}
              </p>
            </div>
          ) : null}
          {error ? <div className="mt-4"><InlineNotice tone="critical" title="Upload needs attention">{error}</InlineNotice></div> : null}
          {phase === 'uploaded' && evidence?.integrityHash ? (
            <div className="mt-4 rounded border border-status-success/50 bg-status-success/10 p-3">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div>
                  <p className="text-xs font-semibold text-status-success">Server-computed SHA-256</p>
                  <code
                    className="mt-1 block break-all font-mono text-xs text-ink"
                    data-testid="server-sha256"
                    title={evidence.integrityHash}
                  >
                    {evidence.integrityHash}
                  </code>
                  <p className="mt-1 text-[10px] text-muted">{evidence.hashAlgorithm} · recorded at {formatDateTime(evidence.updatedAtUtc)}</p>
                </div>
                <Button size="sm" icon={copied ? <Check className="h-3.5 w-3.5" aria-hidden="true" /> : <Copy className="h-3.5 w-3.5" aria-hidden="true" />} onClick={() => void copyHash()}>
                  {copied ? 'Copied' : 'Copy hash'}
                </Button>
              </div>
              <div className="mt-3 flex flex-wrap gap-2">
                <Link to={`/evidence/${evidence.id}`}>
                  <Button size="sm" variant="primary">View evidence details</Button>
                </Link>
                <Link to={`/evidence?caseId=${selectedCaseId}`}>
                  <Button size="sm">Return to evidence library</Button>
                </Link>
              </div>
            </div>
          ) : null}
        </CardBody>
      </Card>

      {resumeState && phase !== 'uploaded' ? (
        <Card className="mb-4">
          <CardBody>
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <p className="text-sm font-semibold text-ink">Unfinished upload found</p>
                <p className="mt-1 font-mono text-xs text-muted">
                  {resumeState.fileName} · {formatBytes(resumeState.receivedBytes)} of{' '}
                  {formatBytes(resumeState.sizeBytes)} · session {resumeState.sessionId}
                </p>
              </div>
              <div className="flex gap-2">
                <Button
                  size="sm"
                  variant="primary"
                  icon={<RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={resumeUpload}
                  disabled={phase === 'uploading'}
                >
                  Resume upload
                </Button>
                <Button size="sm" variant="ghost" onClick={() => void cancelUpload()}>
                  Discard session
                </Button>
              </div>
            </div>
          </CardBody>
        </Card>
      ) : null}

      <div className="grid gap-4 lg:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)]">
        <Card>
          <CardHeader title="Memory image" description="Drag and drop a file or browse. Nothing is uploaded until you confirm." />
          <CardBody>
            <div
              onDragOver={(event) => event.preventDefault()}
              onDrop={onDrop}
              className="flex min-h-48 flex-col items-center justify-center rounded border border-dashed border-line bg-base px-6 text-center"
            >
              <UploadCloud className="mb-3 h-8 w-8 text-accent" aria-hidden="true" />
              <p className="text-sm font-semibold text-ink">Drag and drop memory dump file here</p>
              <p className="mt-1 text-xs text-muted">
                Supported formats: {policy.allowedExtensions.join(', ')}
              </p>
              <input
                ref={fileInputRef}
                id="evidence-file"
                type="file"
                accept={policy.allowedExtensions.join(',')}
                onChange={onFileChange}
                className="sr-only"
              />
              <Button
                className="mt-4"
                variant="primary"
                icon={<FileUp className="h-4 w-4" aria-hidden="true" />}
                onClick={() => fileInputRef.current?.click()}
                disabled={phase === 'uploading'}
              >
                Browse Files
              </Button>
            </div>
            {validationErrors.file ? <p className="mt-2 text-xs text-critical" role="alert">{validationErrors.file}</p> : null}

            {file ? (
              <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded border border-line bg-surface-2 p-3">
                <div className="min-w-0">
                  <p className="truncate font-mono text-xs text-ink" title={file.name}>{file.name}</p>
                  <p className="mt-1 text-[10px] text-muted">{formatBytes(file.size)} · Raw Memory Image</p>
                </div>
                <Badge tone={phase === 'failed' ? 'critical' : phase === 'uploaded' ? 'success' : phase === 'uploading' ? 'medium' : 'neutral'}>
                  {phase === 'waiting' ? 'Waiting' : phase === 'uploading' ? 'Uploading' : phase === 'uploaded' ? 'Uploaded' : 'Failed'}
                </Badge>
              </div>
            ) : null}

            <div className="mt-4 grid gap-3">
              <Field label="Associate with Case?" htmlFor="evidence-case" required error={validationErrors.caseId}>
                <select
                  id="evidence-case"
                  className="h-10 w-full rounded border border-line bg-base px-3 text-sm text-ink"
                  value={selectedCaseId}
                  onChange={(event) => setCaseId(event.target.value)}
                  disabled={phase === 'uploading'}
                >
                  {cases.data?.items.map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.caseNumber} · {item.title}
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Source Hostname / Asset" htmlFor="evidence-hostname" hint="Stored in the evidence description; there is no separate hostname column.">
                <TextInput
                  id="evidence-hostname"
                  value={hostname}
                  onChange={(event) => setHostname(event.target.value)}
                  placeholder="corp.internal"
                  disabled={phase === 'uploading'}
                />
              </Field>
              <Field label="Evidence Description" htmlFor="evidence-description" error={validationErrors.description}>
                <TextArea
                  id="evidence-description"
                  value={description}
                  onChange={(event) => setDescription(event.target.value)}
                  placeholder="Document acquisition method (e.g., WinPmem v4.0), UTC capture time, and chain-of-custody notes..."
                  disabled={phase === 'uploading'}
                />
              </Field>
            </div>
          </CardBody>
        </Card>

        <Card>
          <CardHeader title="Upload rules" description="Honest lifecycle and retry information." />
          <CardBody className="space-y-3 text-xs text-muted">
            <p>
              <span className="font-semibold text-ink">Manual acquisition only.</span> ForensIQ does not collect memory from endpoints.
            </p>
            <p>
              <span className="font-semibold text-ink">Chunk size:</span> {formatBytes(policy.chunkSizeBytes)}. Chunks are sequential; accepted bytes are stored server-side and the SHA-256 is computed from those bytes.
            </p>
            <p>
              <span className="font-semibold text-ink">Raw dump retention:</span> deleted when Volatility processing reaches a terminal state. No secure overwrite is claimed on SSD, cloud, COW or virtualised storage.
            </p>
            <p>
              <span className="font-semibold text-ink">Reconnect:</span> an open session is saved locally so you can select the same file and resume from the server-authoritative chunk index.
            </p>
            {!online ? <InlineNotice tone="critical" title="Offline">Reconnect before uploading the next chunk.</InlineNotice> : null}
            {cases.isError ? (
              <ErrorState
                title="Could not load cases"
                message={cases.error instanceof Error ? cases.error.message : 'Try again.'}
                onRetry={() => void cases.refetch()}
              />
            ) : null}
            <div className="flex flex-wrap gap-2 pt-2">
              <Button
                variant="primary"
                onClick={startUpload}
                disabled={!file || phase === 'uploading' || phase === 'uploaded' || !online}
                loading={phase === 'uploading'}
              >
                Confirm &amp; Upload
              </Button>
              <Button
                variant="ghost"
                onClick={() => void cancelUpload()}
                disabled={phase === 'waiting'}
              >
                Cancel
              </Button>
            </div>
          </CardBody>
        </Card>
      </div>
    </div>
  )
}
