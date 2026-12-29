import { useEffect, useMemo, useRef, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import {
  Crosshair,
  Maximize,
  Network,
  ZoomIn,
  ZoomOut,
} from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody } from '../components/ui/Card'
import { Select } from '../components/ui/Form'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import {
  analysisRunHasResults,
  analysisRunStatusLabels,
  artifactTypeLabels,
  findingSeverityLabels,
  findingSeverityTones,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import {
  artifactRefStableId,
  parseArtifactPayload,
  payloadNumber,
  payloadString,
} from '../lib/artifactData'
import { formatDateTime, truncate } from '../lib/format'
import type {
  AdvisoryFinding,
  AnalysisRunSummary,
  NormalizedArtifact,
} from '../types/api'

const MAX_ARTIFACT_NODES = 48
const MAX_FINDING_NODES = 20
const NODE_W = 190
const ROW_H = 34
const COL_X: Record<NodeKind, number> = {
  process: 30,
  network: 300,
  artifact: 570,
  finding: 840,
}
const GRAPH_W = 1060

type NodeKind = 'process' | 'network' | 'artifact' | 'finding'
type VerificationFilter = 'all' | 'pending' | 'confirmed' | 'falsePositive'

interface GraphNode {
  id: string
  kind: NodeKind
  label: string
  sublabel: string
  suspicious: boolean
  verificationStatus?: number
  severity?: number
  detail: [string, string][]
  artifact?: NormalizedArtifact
  finding?: AdvisoryFinding
  x: number
  y: number
}

interface GraphEdge {
  id: string
  source: string
  target: string
  label: string
  detail: string
}

interface View {
  x: number
  y: number
  k: number
}

const KIND_COLORS: Record<NodeKind, string> = {
  process: 'rgb(var(--c-accent))',
  network: 'rgb(var(--c-high))',
  artifact: 'rgb(var(--c-medium))',
  finding: 'rgb(var(--c-low))',
}

const KIND_LABELS: Record<NodeKind, string> = {
  process: 'Processes',
  network: 'Network',
  artifact: 'Artifacts',
  finding: 'Findings',
}

function kindOf(artifactType: number): NodeKind {
  if (artifactType === 0) return 'process'
  if (artifactType === 1) return 'network'
  return 'artifact'
}

function nodeLabel(artifact: NormalizedArtifact, data: Record<string, unknown>): string {
  if (artifact.artifactType === 0) {
    return payloadString(data, 'imagePath', 'path', 'image') || artifact.name
  }
  if (artifact.artifactType === 1) {
    const remote = payloadString(data, 'remoteAddress', 'remoteAddr')
    const port = payloadNumber(data, 'remotePort')
    if (remote) return port !== null ? `${remote}:${port}` : remote
  }
  return artifact.name
}

function nodeSublabel(artifact: NormalizedArtifact, data: Record<string, unknown>): string {
  if (artifact.artifactType === 0) {
    const pid = payloadNumber(data, 'pid')
    const user = payloadString(data, 'user', 'userName', 'username')
    return [pid !== null ? `PID ${pid}` : null, user || null].filter(Boolean).join(' · ') || artifactTypeLabels[artifact.artifactType]
  }
  if (artifact.artifactType === 1) {
    const proc = payloadString(data, 'processName', 'process')
    const state = payloadString(data, 'state')
    return [proc || null, state || null].filter(Boolean).join(' · ') || artifactTypeLabels[artifact.artifactType]
  }
  const pid = payloadNumber(data, 'pid', 'processId')
  return pid !== null ? `PID ${pid}` : artifactTypeLabels[artifact.artifactType]
}

function artifactDetail(
  artifact: NormalizedArtifact,
  data: Record<string, unknown>,
  indicators: string[],
): [string, string][] {
  const rows: [string, string][] = [
    ['Type', artifactTypeLabels[artifact.artifactType]],
    ['Stable ID', artifact.stableId],
  ]
  const push = (label: string, value: unknown) => {
    if (typeof value === 'string' && value !== '') rows.push([label, value])
    else if (typeof value === 'number' && Number.isFinite(value)) rows.push([label, String(value)])
  }
  const pushStr = (label: string, ...keys: string[]) => {
    const value = payloadString(data, ...keys)
    if (value !== '') rows.push([label, value])
  }
  const pushNum = (label: string, ...keys: string[]) => {
    const value = payloadNumber(data, ...keys)
    if (value !== null) rows.push([label, String(value)])
  }
  pushNum('PID', 'pid', 'processId')
  pushNum('PPID', 'parentPid', 'ppid')
  pushStr('Command line', 'commandLine', 'command_line')
  pushStr('Image path', 'imagePath', 'path', 'image')
  pushStr('User', 'user', 'userName', 'username')
  pushStr('Remote address', 'remoteAddress', 'remoteAddr')
  pushNum('Remote port', 'remotePort')
  pushStr('Local address', 'localAddress', 'localAddr')
  pushNum('Local port', 'localPort')
  pushStr('Protocol', 'protocol')
  pushStr('State', 'state')
  pushStr('Process', 'processName', 'process')
  pushStr('Path', 'binaryPath', 'path')
  pushStr('Key', 'key')
  pushStr('Value', 'value')
  pushStr('Name', 'name')
  pushStr('Display name', 'displayName')
  pushStr('Start type', 'startType')
  pushStr('Signature', 'signature')
  pushStr('Company', 'company')
  push('Signed', typeof data.signed === 'boolean' ? (data.signed ? 'yes' : 'no') : null)
  pushStr('Data', 'data')
  pushStr('Start time', 'startTime')
  pushStr('Integrity', 'integrityLevel', 'signatureStatus')
  if (indicators.length > 0) rows.push(['Indicators', indicators.join(', ')])
  if (artifact.occurredAtUtc) rows.push(['Observed', formatDateTime(artifact.occurredAtUtc)])
  return rows
}

function findingDetail(finding: AdvisoryFinding): [string, string][] {
  const rows: [string, string][] = [
    ['Severity', findingSeverityLabels[finding.severity]],
    ['Review status', verificationStatusLabels[finding.verificationStatus]],
    ['Category', finding.category],
    ['Risk score', String(finding.riskScore)],
    ['Evidence refs', String(finding.evidenceReferences.length)],
  ]
  if (finding.attackTechniqueId) {
    rows.push(['ATT&CK', [finding.attackTechniqueId, finding.attackTactic].filter(Boolean).join(' · ')])
  }
  if (finding.aiConfidence !== null) {
    const percent = finding.aiConfidence <= 1 ? finding.aiConfidence * 100 : finding.aiConfidence
    rows.push(['AI confidence', `${Math.round(percent)}%`])
  }
  return rows
}

function buildGraph(
  artifacts: NormalizedArtifact[],
  findings: AdvisoryFinding[],
  enabledKinds: ReadonlySet<NodeKind>,
  suspiciousOnly: boolean,
  verificationFilter: VerificationFilter,
): { nodes: GraphNode[]; edges: GraphEdge[]; height: number } {
  const payloads = new Map<string, ReturnType<typeof parseArtifactPayload>>()
  for (const artifact of artifacts) {
    payloads.set(artifact.stableId, parseArtifactPayload(artifact.dataJson))
  }

  const visibleArtifacts = artifacts
    .filter((artifact) => {
      const kind = kindOf(artifact.artifactType)
      if (!enabledKinds.has(kind)) return false
      if (suspiciousOnly && !artifact.isSuspicious) return false
      return true
    })
    .sort((a, b) => {
      if (a.isSuspicious !== b.isSuspicious) return a.isSuspicious ? -1 : 1
      return a.artifactType - b.artifactType
    })
    .slice(0, MAX_ARTIFACT_NODES)

  const visibleFindings = findings
    .filter((finding) => {
      if (!enabledKinds.has('finding')) return false
      if (suspiciousOnly && finding.severity === 0) return false // hide Low-severity findings
      if (verificationFilter === 'pending' && finding.verificationStatus !== 0) return false
      if (verificationFilter === 'confirmed' && finding.verificationStatus !== 1) return false
      if (verificationFilter === 'falsePositive' && finding.verificationStatus !== 2) return false
      return true
    })
    .slice(0, MAX_FINDING_NODES)

  const nodeByArtifactId = new Map<string, GraphNode>()
  const artifactNodes: GraphNode[] = visibleArtifacts.map((artifact) => {
    const payload = payloads.get(artifact.stableId)!
    const kind = kindOf(artifact.artifactType)
    return {
      id: `a:${artifact.stableId}`,
      kind,
      label: nodeLabel(artifact, payload.data),
      sublabel: nodeSublabel(artifact, payload.data),
      suspicious: artifact.isSuspicious,
      detail: artifactDetail(artifact, payload.data, payload.indicators),
      artifact,
      x: COL_X[kind],
      y: 0,
    }
  })
  for (const node of artifactNodes) {
    nodeByArtifactId.set(node.artifact!.stableId, node)
  }

  const findingNodes: GraphNode[] = visibleFindings.map((finding) => ({
    id: `f:${finding.findingId}`,
    kind: 'finding',
    label: truncate(finding.title, 34),
    sublabel: `${findingSeverityLabels[finding.severity]} · ${verificationStatusLabels[finding.verificationStatus]}`,
    suspicious: finding.severity >= 2,
    verificationStatus: finding.verificationStatus,
    severity: finding.severity,
    detail: findingDetail(finding),
    finding,
    x: COL_X.finding,
    y: 0,
  }))

  // Lay out nodes in columns.
  const counts: Record<NodeKind, number> = { process: 0, network: 0, artifact: 0, finding: 0 }
  const all = [...artifactNodes, ...findingNodes]
  for (const node of all) {
    const index = counts[node.kind]++
    node.y = 40 + index * ROW_H
  }
  const height = Math.max(360, Math.max(...Object.values(counts)) * ROW_H + 60)

  // Edges.
  const edges: GraphEdge[] = []
  const processNodes = artifactNodes.filter((node) => node.kind === 'process')
  const processByPid = new Map<number, GraphNode>()
  const processByName = new Map<string, GraphNode>()
  for (const node of processNodes) {
    const payload = payloads.get(node.artifact!.stableId)!
    const pid = payloadNumber(payload.data, 'pid')
    if (pid !== null) processByPid.set(pid, node)
    const name = payloadString(payload.data, 'imagePath', 'path', 'image') || node.artifact!.name
    const base = name.split(/[\\/]/).pop()?.toLowerCase()
    if (base) processByName.set(base, node)
    processByName.set(node.artifact!.name.toLowerCase(), node)
  }

  const seenEdgeKeys = new Set<string>()
  const pushEdge = (source: GraphNode, target: GraphNode, label: string, detail: string) => {
    if (source.id === target.id) return
    const key = `${source.id}->${target.id}:${label}`
    if (seenEdgeKeys.has(key)) return
    seenEdgeKeys.add(key)
    edges.push({ id: key, source: source.id, target: target.id, label, detail })
  }

  for (const node of artifactNodes) {
    const artifact = node.artifact!
    const payload = payloads.get(artifact.stableId)!
    const data = payload.data

    if (artifact.artifactType === 0) {
      const pid = payloadNumber(data, 'pid')
      const ppid = payloadNumber(data, 'parentPid', 'ppid')
      if (pid !== null && ppid !== null && ppid !== pid) {
        const parent = processByPid.get(ppid)
        if (parent) {
          pushEdge(parent, node, 'spawns', `PID ${ppid} spawned PID ${pid}`)
        }
      }
    } else if (artifact.artifactType === 1) {
      const procName = payloadString(data, 'processName', 'process')
      const proc =
        (procName ? processByName.get(procName.toLowerCase()) : undefined) ??
        (() => {
          const ownerPid = payloadNumber(data, 'pid', 'processId')
          return ownerPid !== null ? processByPid.get(ownerPid) : undefined
        })()
      if (proc) {
        const remote = payloadString(data, 'remoteAddress', 'remoteAddr')
        const port = payloadNumber(data, 'remotePort')
        pushEdge(
          proc,
          node,
          'connects',
          `PID connection${remote ? ` to ${remote}${port !== null ? `:${port}` : ''}` : ''}`,
        )
      }
    } else {
      const pid = payloadNumber(data, 'pid', 'processId')
      if (pid !== null) {
        const proc = processByPid.get(pid)
        if (proc) {
          pushEdge(node, proc, 'runs in', `${artifactTypeLabels[artifact.artifactType]} associated with PID ${pid}`)
        }
      }
    }
  }

  // Finding → artifact evidence edges.
  for (const node of findingNodes) {
    for (const ref of node.finding!.evidenceReferences) {
      const stableId = artifactRefStableId(ref)
      if (!stableId) continue
      const target = nodeByArtifactId.get(stableId)
      if (target) {
        pushEdge(node, target, 'evidence', `Finding cites artifact ${stableId}`)
      }
    }
  }

  return { nodes: all, edges, height }
}

export function CorrelationPage() {
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [runId, setRunId] = useState<number | undefined>(undefined)
  const [enabledKinds, setEnabledKinds] = useState<ReadonlySet<NodeKind>>(
    () => new Set<NodeKind>(['process', 'network', 'artifact', 'finding']),
  )
  const [suspiciousOnly, setSuspiciousOnly] = useState(false)
  const [verificationFilter, setVerificationFilter] = useState<VerificationFilter>('all')
  const [selected, setSelected] = useState<{ type: 'node' | 'edge'; id: string } | null>(null)
  const [view, setView] = useState<View>({ x: 0, y: 0, k: 1 })
  const svgRef = useRef<SVGSVGElement>(null)
  const dragRef = useRef<{ startX: number; startY: number; viewX: number; viewY: number } | null>(null)

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const runs = useQuery({
    queryKey: ['analysis-runs', 'correlation', effectiveCaseId],
    queryFn: ({ signal }) => analysisApi.listRuns(effectiveCaseId!, { pageSize: 100 }, signal),
    enabled: effectiveCaseId !== undefined,
  })
  const completedRuns = (runs.data?.items ?? []).filter((run: AnalysisRunSummary) =>
    analysisRunHasResults(run.status),
  )
  const effectiveRunId = runId ?? completedRuns[0]?.analysisRunId

  const artifacts = useQuery({
    queryKey: ['run-artifacts', 'correlation', effectiveRunId],
    queryFn: ({ signal }) =>
      analysisApi.listArtifacts(effectiveRunId!, { pageSize: 100 }, signal),
    enabled: effectiveRunId !== undefined,
  })
  const results = useQuery({
    queryKey: ['analysis-results', 'correlation', effectiveRunId],
    queryFn: ({ signal }) => analysisApi.getResults(effectiveRunId!, { pageSize: 100 }, signal),
    enabled: effectiveRunId !== undefined,
  })
  const status = useQuery({
    queryKey: ['analysis-status', 'correlation', effectiveRunId],
    queryFn: ({ signal }) => analysisApi.getStatus(effectiveRunId!, signal),
    enabled: effectiveRunId !== undefined,
  })

  const graph = useMemo(
    () =>
      buildGraph(
        artifacts.data?.items ?? [],
        results.data?.findings ?? [],
        enabledKinds,
        suspiciousOnly,
        verificationFilter,
      ),
    [artifacts.data, results.data, enabledKinds, suspiciousOnly, verificationFilter],
  )

  const nodeById = useMemo(
    () => new Map(graph.nodes.map((node) => [node.id, node])),
    [graph.nodes],
  )
  const edgeById = useMemo(
    () => new Map(graph.edges.map((edge) => [edge.id, edge])),
    [graph.edges],
  )

  const highlightIds = useMemo(() => {
    if (!selected) return null
    if (selected.type === 'edge') {
      const edge = edgeById.get(selected.id)
      return edge ? new Set([edge.source, edge.target]) : null
    }
    const connected = new Set<string>([selected.id])
    for (const edge of graph.edges) {
      if (edge.source === selected.id) connected.add(edge.target)
      if (edge.target === selected.id) connected.add(edge.source)
    }
    return connected
  }, [selected, edgeById, graph.edges])

  const selectedNode = selected?.type === 'node' ? nodeById.get(selected.id) : undefined
  const selectedEdge = selected?.type === 'edge' ? edgeById.get(selected.id) : undefined

  // Non-passive wheel listener for zoom.
  useEffect(() => {
    const svg = svgRef.current
    if (!svg) return
    const onWheel = (event: WheelEvent) => {
      event.preventDefault()
      const rect = svg.getBoundingClientRect()
      const px = event.clientX - rect.left
      const py = event.clientY - rect.top
      setView((current) => {
        const factor = event.deltaY < 0 ? 1.12 : 0.89
        const k = Math.min(2.5, Math.max(0.35, current.k * factor))
        const scale = k / current.k
        return {
          k,
          x: px - (px - current.x) * scale,
          y: py - (py - current.y) * scale,
        }
      })
    }
    svg.addEventListener('wheel', onWheel, { passive: false })
    return () => svg.removeEventListener('wheel', onWheel)
  }, [])

  function zoomBy(factor: number) {
    setView((current) => ({ ...current, k: Math.min(2.5, Math.max(0.35, current.k * factor)) }))
  }

  function fitToScreen() {
    const container = svgRef.current?.parentElement
    if (!container || graph.nodes.length === 0) {
      setView({ x: 0, y: 0, k: 1 })
      return
    }
    const bounds = graph.nodes.reduce(
      (acc, node) => ({
        minX: Math.min(acc.minX, node.x),
        maxX: Math.max(acc.maxX, node.x + NODE_W),
        minY: Math.min(acc.minY, node.y - 10),
        maxY: Math.max(acc.maxY, node.y + 20),
      }),
      { minX: Infinity, maxX: -Infinity, minY: Infinity, maxY: -Infinity },
    )
    const width = bounds.maxX - bounds.minX + 40
    const heightPx = bounds.maxY - bounds.minY + 40
    const cw = container.clientWidth
    const ch = container.clientHeight
    const k = Math.min(1.4, cw / width, ch / heightPx, 1)
    setView({
      k,
      x: (cw - width * k) / 2 - bounds.minX * k,
      y: (ch - heightPx * k) / 2 - bounds.minY * k,
    })
  }

  function toggleKind(kind: NodeKind) {
    setEnabledKinds((current) => {
      const next = new Set(current)
      if (next.has(kind)) next.delete(kind)
      else next.add(kind)
      return next
    })
  }

  const toolLabel = `${status.data?.volatilityToolName ?? ''} ${status.data?.volatilityToolVersion ?? ''}`
  const isSimulated = toolLabel.toLowerCase().includes('mock')
  const isLoading =
    runs.isLoading || cases.isLoading || artifacts.isLoading || results.isLoading

  return (
    <div>
      <PageHeader
        eyebrow="Artifact analysis"
        title="Correlation Graph"
        description="Entities and relationships reconstructed from normalized artifacts and advisory findings of a completed run."
      />

      <Card>
        <div className="flex flex-wrap items-end gap-3 border-b border-line p-4">
          <CaseSelect
            value={effectiveCaseId}
            onChange={(next) => {
              setCaseId(next)
              setRunId(undefined)
              setSelected(null)
            }}
          />
          <div className="flex items-end gap-2">
            <label className="field-label mb-0" htmlFor="graph-run">
              Analysis run
            </label>
            <Select
              id="graph-run"
              aria-label="Analysis run"
              value={effectiveRunId?.toString() ?? ''}
              onChange={(event) => {
                setRunId(Number(event.target.value))
                setSelected(null)
              }}
              className="h-10 w-72 max-w-full"
              disabled={completedRuns.length === 0}
            >
              {completedRuns.length === 0 ? <option value="">No completed runs</option> : null}
              {completedRuns.map((run) => (
                <option key={run.analysisRunId} value={run.analysisRunId}>
                  RUN-{run.analysisRunId} · {analysisRunStatusLabels[run.status]}
                </option>
              ))}
            </Select>
          </div>
          {status.data ? (
            <Badge tone={isSimulated ? 'medium' : 'neutral'}>
              {isSimulated
                ? 'Simulated analysis pipeline'
                : `${status.data.volatilityToolName} ${status.data.volatilityToolVersion}`.trim()}
            </Badge>
          ) : null}
        </div>

        <div className="flex flex-wrap items-center gap-x-5 gap-y-2 border-b border-line px-4 py-3">
          {(Object.keys(KIND_LABELS) as NodeKind[]).map((kind) => (
            <label key={kind} className="inline-flex cursor-pointer items-center gap-1.5 text-xs text-ink">
              <input
                type="checkbox"
                checked={enabledKinds.has(kind)}
                onChange={() => toggleKind(kind)}
                className="h-3.5 w-3.5 rounded-sm border border-line bg-base accent-accent"
              />
              <span
                className="inline-block h-2.5 w-2.5 rounded-full"
                style={{ backgroundColor: KIND_COLORS[kind] }}
                aria-hidden="true"
              />
              {KIND_LABELS[kind]}
            </label>
          ))}
          <label className="inline-flex cursor-pointer items-center gap-1.5 text-xs text-ink">
            <input
              type="checkbox"
              checked={suspiciousOnly}
              onChange={(event) => setSuspiciousOnly(event.target.checked)}
              className="h-3.5 w-3.5 rounded-sm border border-line bg-base accent-accent"
            />
            Suspicious only
          </label>
          <label className="inline-flex items-center gap-1.5 text-xs text-muted">
            Findings:
            <Select
              value={verificationFilter}
              onChange={(event) => setVerificationFilter(event.target.value as VerificationFilter)}
              className="h-8 w-36 text-xs"
              aria-label="Filter findings by review status"
            >
              <option value="all">All statuses</option>
              <option value="pending">Pending review</option>
              <option value="confirmed">Confirmed</option>
              <option value="falsePositive">False positive</option>
            </Select>
          </label>
          <div className="ml-auto flex items-center gap-1">
            <Button size="sm" variant="ghost" onClick={() => zoomBy(1 / 1.2)} aria-label="Zoom out">
              <ZoomOut className="h-4 w-4" aria-hidden="true" />
            </Button>
            <Button size="sm" variant="ghost" onClick={() => zoomBy(1.2)} aria-label="Zoom in">
              <ZoomIn className="h-4 w-4" aria-hidden="true" />
            </Button>
            <Button size="sm" variant="ghost" onClick={fitToScreen} aria-label="Fit to screen">
              <Maximize className="h-4 w-4" aria-hidden="true" />
            </Button>
            <Button
              size="sm"
              variant="ghost"
              onClick={() => setView({ x: 0, y: 0, k: 1 })}
              aria-label="Reset view"
            >
              <Crosshair className="h-4 w-4" aria-hidden="true" />
            </Button>
          </div>
        </div>

        <CardBody className="relative p-0">
          {runs.isError ? (
            <ErrorState
              title="Could not load analysis runs"
              message={runs.error instanceof Error ? runs.error.message : 'Try again.'}
              onRetry={() => void runs.refetch()}
            />
          ) : isLoading ? (
            <div className="space-y-3 p-4">
              {Array.from({ length: 4 }).map((_, index) => (
                <Skeleton key={index} className="h-10 w-full" />
              ))}
            </div>
          ) : effectiveCaseId === undefined || completedRuns.length === 0 ? (
            <EmptyState
              title={effectiveCaseId === undefined ? 'No cases in scope' : 'No completed analysis runs'}
              description="The correlation graph is built from normalized artifacts and findings produced by a completed analysis run."
              icon={<Network className="h-6 w-6" />}
              action={
                effectiveCaseId !== undefined ? (
                  <Link to={`/evidence?caseId=${effectiveCaseId}`}>
                    <Button size="sm" variant="primary">Open evidence</Button>
                  </Link>
                ) : undefined
              }
            />
          ) : artifacts.isError || results.isError ? (
            <ErrorState
              title="Could not load graph data"
              message={
                (artifacts.error ?? results.error) instanceof Error
                  ? ((artifacts.error ?? results.error) as Error).message
                  : 'Try again.'
              }
              onRetry={() => {
                void artifacts.refetch()
                void results.refetch()
              }}
            />
          ) : graph.nodes.length === 0 ? (
            <div className="px-6 py-12 text-center">
              <Network className="mx-auto mb-3 h-6 w-6 text-muted" aria-hidden="true" />
              <p className="text-sm font-semibold text-ink">Nothing to graph</p>
              <p className="mt-1 text-xs text-muted">
                Enable a node type above or pick a run that produced artifacts.
              </p>
            </div>
          ) : (
            <div className="relative">
              <svg
                ref={svgRef}
                viewBox={`0 0 ${GRAPH_W} ${graph.height}`}
                className="h-[560px] w-full cursor-grab touch-none select-none active:cursor-grabbing"
                role="img"
                aria-label="Correlation graph of processes, network connections, artifacts and findings"
                onPointerDown={(event) => {
                  if (event.target === event.currentTarget || (event.target as Element).tagName === 'rect') {
                    dragRef.current = {
                      startX: event.clientX,
                      startY: event.clientY,
                      viewX: view.x,
                      viewY: view.y,
                    }
                    ;(event.target as Element).setPointerCapture?.(event.pointerId)
                  }
                }}
                onPointerMove={(event) => {
                  const drag = dragRef.current
                  if (!drag) return
                  const rect = svgRef.current?.getBoundingClientRect()
                  if (!rect) return
                  const scale = rect.width / GRAPH_W
                  setView((current) => ({
                    ...current,
                    x: drag.viewX + (event.clientX - drag.startX) / scale,
                    y: drag.viewY + (event.clientY - drag.startY) / scale,
                  }))
                }}
                onPointerUp={() => {
                  dragRef.current = null
                }}
                onPointerLeave={() => {
                  dragRef.current = null
                }}
              >
                <defs>
                  <marker
                    id="edge-arrow"
                    viewBox="0 0 10 10"
                    refX="9"
                    refY="5"
                    markerWidth="7"
                    markerHeight="7"
                    orient="auto-start-reverse"
                  >
                    <path d="M 0 0 L 10 5 L 0 10 z" fill="rgb(var(--c-muted))" />
                  </marker>
                </defs>
                <rect
                  x={0}
                  y={0}
                  width={GRAPH_W}
                  height={graph.height}
                  fill="transparent"
                />
                <g transform={`translate(${view.x} ${view.y}) scale(${view.k})`}>
                  {graph.edges.map((edge) => {
                    const source = nodeById.get(edge.source)
                    const target = nodeById.get(edge.target)
                    if (!source || !target) return null
                    const x1 = source.x + NODE_W
                    const y1 = source.y + 10
                    const x2 = target.x
                    const y2 = target.y + 10
                    const mx = (x1 + x2) / 2
                    const dimmed = highlightIds !== null && !highlightIds.has(source.id) && !highlightIds.has(target.id)
                    const selectedEdgeHere = selected?.type === 'edge' && selected.id === edge.id
                    return (
                      <g key={edge.id}>
                        <path
                          d={`M ${x1} ${y1} C ${mx} ${y1}, ${mx} ${y2}, ${x2} ${y2}`}
                          fill="none"
                          stroke={
                            selectedEdgeHere
                              ? 'rgb(var(--c-accent))'
                              : 'rgb(var(--c-muted))'
                          }
                          strokeWidth={selectedEdgeHere ? 2.4 : 1.2}
                          strokeOpacity={dimmed ? 0.12 : selectedEdgeHere ? 1 : 0.55}
                          markerEnd="url(#edge-arrow)"
                        />
                        <path
                          d={`M ${x1} ${y1} C ${mx} ${y1}, ${mx} ${y2}, ${x2} ${y2}`}
                          fill="none"
                          stroke="transparent"
                          strokeWidth={14}
                          className="cursor-pointer"
                          onClick={() => setSelected({ type: 'edge', id: edge.id })}
                        >
                          <title>{`${edge.label}: ${edge.detail}`}</title>
                        </path>
                      </g>
                    )
                  })}
                  {graph.nodes.map((node) => {
                    const dimmed = highlightIds !== null && !highlightIds.has(node.id)
                    const selectedHere = selected?.type === 'node' && selected.id === node.id
                    const fill = node.kind === 'finding' && node.verificationStatus === 1
                      ? 'rgb(var(--c-success))'
                      : node.kind === 'finding' && node.verificationStatus === 2
                        ? 'rgb(var(--c-low))'
                        : KIND_COLORS[node.kind]
                    return (
                      <g
                        key={node.id}
                        transform={`translate(${node.x} ${node.y - 8})`}
                        opacity={dimmed ? 0.2 : 1}
                        className="cursor-pointer"
                        onClick={() => setSelected({ type: 'node', id: node.id })}
                        role="button"
                        aria-label={`${KIND_LABELS[node.kind]}: ${node.label}`}
                      >
                        <rect
                          width={NODE_W}
                          height={36}
                          rx={7}
                          fill="rgb(var(--c-surface-2))"
                          stroke={selectedHere ? 'rgb(var(--c-accent))' : node.suspicious ? 'rgb(var(--c-high))' : 'rgb(var(--c-line))'}
                          strokeWidth={selectedHere ? 2.4 : node.suspicious ? 1.8 : 1}
                        />
                        <circle cx={14} cy={18} r={5} fill={fill} />
                        <text
                          x={26}
                          y={15}
                          fontSize={10.5}
                          fontWeight={600}
                          fill="rgb(var(--c-ink))"
                        >
                          {node.label.length > 26 ? `${node.label.slice(0, 25)}…` : node.label}
                        </text>
                        <text x={26} y={28} fontSize={9} fill="rgb(var(--c-muted))">
                          {node.sublabel.length > 30 ? `${node.sublabel.slice(0, 29)}…` : node.sublabel}
                        </text>
                        {node.kind === 'finding' ? (
                          <text x={NODE_W - 8} y={15} fontSize={8.5} textAnchor="end" fill={fill}>
                            {node.verificationStatus === 1 ? 'confirmed' : node.verificationStatus === 2 ? 'false+' : 'pending'}
                          </text>
                        ) : null}
                      </g>
                    )
                  })}
                </g>
              </svg>

              {(selectedNode || selectedEdge) && (
                <div className="absolute right-3 top-3 w-80 max-w-[calc(100%-1.5rem)] rounded-lg border border-line bg-surface p-3 shadow-lg">
                  {selectedNode ? (
                    <NodeInspector node={selectedNode} runId={effectiveRunId} onClose={() => setSelected(null)} />
                  ) : selectedEdge ? (
                    <EdgeInspector edge={selectedEdge} onClose={() => setSelected(null)} />
                  ) : null}
                </div>
              )}

              <div className="pointer-events-none absolute bottom-2 left-3 flex flex-wrap items-center gap-x-3 gap-y-1 rounded-md border border-line bg-surface/90 px-2.5 py-1.5 text-[10px] text-muted">
                <span className="font-semibold uppercase tracking-wide">Legend</span>
                {(Object.keys(KIND_LABELS) as NodeKind[])
                  .filter((kind) => enabledKinds.has(kind))
                  .map((kind) => (
                    <span key={kind} className="inline-flex items-center gap-1">
                      <span className="inline-block h-2 w-2 rounded-full" style={{ backgroundColor: KIND_COLORS[kind] }} />
                      {KIND_LABELS[kind]}
                    </span>
                  ))}
                <span>drag to pan · scroll to zoom · click node/edge for details</span>
              </div>
            </div>
          )}
        </CardBody>
      </Card>
    </div>
  )
}

function NodeInspector({
  node,
  runId,
  onClose,
}: {
  node: GraphNode
  runId: number | undefined
  onClose: () => void
}) {
  return (
    <div>
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="text-[10px] font-semibold uppercase tracking-wide text-muted">
            {KIND_LABELS[node.kind]}
          </p>
          <p className="truncate text-sm font-semibold text-ink" title={node.label}>
            {node.label}
          </p>
          <p className="truncate text-[11px] text-muted" title={node.sublabel}>
            {node.sublabel}
          </p>
        </div>
        <Button size="sm" variant="ghost" onClick={onClose} aria-label="Close details">
          ×
        </Button>
      </div>
      <div className="mt-2 flex flex-wrap gap-1.5">
        {node.suspicious ? <Badge tone="high">Suspicious</Badge> : <Badge tone="neutral">Normal</Badge>}
        {node.kind === 'finding' && node.finding ? (
          <>
            <Badge tone={findingSeverityTones[node.finding.severity]}>
              {findingSeverityLabels[node.finding.severity]}
            </Badge>
            <Badge tone={verificationStatusTones[node.finding.verificationStatus]}>
              {verificationStatusLabels[node.finding.verificationStatus]}
            </Badge>
          </>
        ) : null}
      </div>
      {node.kind === 'finding' && node.finding ? (
        <p className="mt-2 text-xs leading-relaxed text-ink">{node.finding.description}</p>
      ) : null}
      <dl className="mt-2 max-h-56 space-y-1 overflow-y-auto text-[11px]">
        {node.detail.map(([label, value]) => (
          <div key={label} className="flex gap-2">
            <dt className="w-24 shrink-0 text-muted">{label}</dt>
            <dd className="min-w-0 break-all font-mono text-ink">{value}</dd>
          </div>
        ))}
      </dl>
      {runId !== undefined ? (
        <Link
          to={`/analysis-runs/${runId}`}
          className="mt-2 inline-block text-[11px] font-medium text-accent hover:underline"
        >
          Open run results
        </Link>
      ) : null}
    </div>
  )
}

function EdgeInspector({ edge, onClose }: { edge: GraphEdge; onClose: () => void }) {
  return (
    <div>
      <div className="flex items-start justify-between gap-2">
        <div>
          <p className="text-[10px] font-semibold uppercase tracking-wide text-muted">Relationship</p>
          <p className="text-sm font-semibold text-ink">{edge.label}</p>
        </div>
        <Button size="sm" variant="ghost" onClick={onClose} aria-label="Close details">
          ×
        </Button>
      </div>
      <p className="mt-2 text-xs leading-relaxed text-ink">{edge.detail}</p>
      <p className="mt-2 text-[11px] text-muted">
        Derived from normalized artifact fields (PID/PPID, process name, remote endpoint, evidence
        references). Relationships are reconstructed, not asserted by the analysis engine.
      </p>
    </div>
  )
}
