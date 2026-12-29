import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { ChevronDown, ChevronRight, GitBranch, Search } from 'lucide-react'
import { analysisApi } from '../api/analysis'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody } from '../components/ui/Card'
import { Select, TextInput } from '../components/ui/Form'
import { Drawer } from '../components/ui/Dialog'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import {
  analysisRunHasResults,
  analysisRunStatusLabels,
  findingSeverityTones,
  findingSeverityLabels,
  verificationStatusLabels,
  verificationStatusTones,
} from '../lib/labels'
import {
  parseArtifactPayload,
  payloadNumber,
  payloadString,
} from '../lib/artifactData'
import { formatDateTime, truncate } from '../lib/format'
import { cn } from '../lib/cn'
import type { AdvisoryFinding, NormalizedArtifact } from '../types/api'

interface ProcessInfo {
  pid: number | null
  ppid: number | null
  commandLine: string
  imagePath: string
  user: string
}

interface TreeNode {
  artifact: NormalizedArtifact
  info: ProcessInfo
  children: TreeNode[]
  depth: number
  hasChildren: boolean
}

function parseProcess(artifact: NormalizedArtifact): ProcessInfo {
  const { data } = parseArtifactPayload(artifact.dataJson)
  return {
    pid: payloadNumber(data, 'pid'),
    ppid: payloadNumber(data, 'parentPid', 'ppid'),
    commandLine: payloadString(data, 'commandLine', 'command_line'),
    imagePath: payloadString(data, 'imagePath', 'path', 'image'),
    user: payloadString(data, 'user', 'userName', 'username'),
  }
}

function buildTree(artifacts: NormalizedArtifact[]): TreeNode[] {
  const nodes = new Map<number, TreeNode>()
  const orphans: TreeNode[] = []

  for (const artifact of artifacts) {
    const info = parseProcess(artifact)
    const node: TreeNode = { artifact, info, children: [], depth: 0, hasChildren: false }
    if (info.pid !== null && !nodes.has(info.pid)) {
      nodes.set(info.pid, node)
    } else {
      orphans.push(node)
    }
  }

  const roots: TreeNode[] = [...orphans]
  for (const node of nodes.values()) {
    const parent = node.info.ppid !== null ? nodes.get(node.info.ppid) : undefined
    if (parent && parent !== node) {
      parent.children.push(node)
      parent.hasChildren = true
    } else {
      roots.push(node)
    }
  }

  const assignDepth = (list: TreeNode[], depth: number) => {
    for (const node of list) {
      node.depth = depth
      node.hasChildren = node.children.length > 0
      assignDepth(node.children, depth + 1)
    }
  }
  assignDepth(roots, 0)
  return roots
}

function flattenVisible(
  nodes: TreeNode[],
  collapsed: ReadonlySet<number>,
): { node: TreeNode; hiddenChildren: number }[] {
  const out: { node: TreeNode; hiddenChildren: number }[] = []
  const walk = (list: TreeNode[]) => {
    for (const node of list) {
      const key = node.info.pid ?? -1 - out.length
      const isCollapsed = node.hasChildren && collapsed.has(key)
      const hidden = isCollapsed
        ? countDescendants(node) - 1
        : 0
      out.push({ node, hiddenChildren: hidden })
      if (!isCollapsed) {
        walk(node.children)
      }
    }
  }
  walk(nodes)
  return out
}

function countDescendants(node: TreeNode): number {
  let count = 1
  for (const child of node.children) {
    count += countDescendants(child)
  }
  return count
}

function nodeMatches(node: TreeNode, term: string): boolean {
  if (!term) return true
  const haystack = [
    node.artifact.name,
    node.info.commandLine,
    node.info.imagePath,
    node.info.user,
    node.info.pid?.toString() ?? '',
    node.artifact.stableId,
    ...node.artifact.indicators,
  ]
    .join(' ')
    .toLowerCase()
  return haystack.includes(term)
}

/** Keeps matching nodes plus their ancestors so the tree stays connected. */
function filterTree(nodes: TreeNode[], term: string, suspiciousOnly: boolean): TreeNode[] {
  const clone = (node: TreeNode): TreeNode => ({
    ...node,
    children: node.children.map(clone),
  })

  const walk = (node: TreeNode): TreeNode | null => {
    const children = node.children
      .map(walk)
      .filter((child): child is TreeNode => child !== null)
    const selfMatches =
      (!suspiciousOnly || node.artifact.isSuspicious) &&
      (term === '' || nodeMatches(node, term))
    const childMatches = children.length > 0

    if (suspiciousOnly && term === '' && !node.artifact.isSuspicious && !childMatches) {
      return null
    }

    if (!selfMatches && !childMatches && term !== '') {
      return null
    }

    if (!selfMatches && childMatches && suspiciousOnly) {
      // Keep ancestors of suspicious matches even when they are not suspicious themselves.
      return { ...clone(node), children }
    }

    if (!selfMatches && childMatches && term !== '') {
      return { ...clone(node), children }
    }

    return { ...clone(node), children }
  }

  return nodes
    .map(walk)
    .filter((node): node is TreeNode => node !== null)
}

export function ProcessTreePage() {
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  const [runId, setRunId] = useState<number | undefined>(undefined)
  const [filter, setFilter] = useState('')
  const [suspiciousOnly, setSuspiciousOnly] = useState(false)
  const [collapsed, setCollapsed] = useState<ReadonlySet<number>>(new Set())
  const [selected, setSelected] = useState<NormalizedArtifact | null>(null)

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const runs = useQuery({
    queryKey: ['analysis-runs', 'tree', effectiveCaseId],
    queryFn: ({ signal }) =>
      analysisApi.listRuns(effectiveCaseId!, { pageSize: 100 }, signal),
    enabled: effectiveCaseId !== undefined,
  })

  const completedRuns = (runs.data?.items ?? []).filter((run) => analysisRunHasResults(run.status))
  const effectiveRunId = runId ?? completedRuns[0]?.analysisRunId

  const artifacts = useQuery({
    queryKey: ['run-artifacts', 'processes', effectiveRunId],
    queryFn: ({ signal }) =>
      analysisApi.listArtifacts(
        effectiveRunId!,
        { artifactType: 0, pageSize: 100 },
        signal,
      ),
    enabled: effectiveRunId !== undefined,
  })

  const results = useQuery({
    queryKey: ['analysis-results', 'tree', effectiveRunId],
    queryFn: ({ signal }) => analysisApi.getResults(effectiveRunId!, { pageSize: 100 }, signal),
    enabled: effectiveRunId !== undefined,
  })

  const status = useQuery({
    queryKey: ['analysis-status', effectiveRunId],
    queryFn: ({ signal }) => analysisApi.getStatus(effectiveRunId!, signal),
    enabled: effectiveRunId !== undefined,
  })

  const processes = useMemo(() => artifacts.data?.items ?? [], [artifacts.data])
  const suspiciousCount = useMemo(
    () => processes.filter((artifact) => artifact.isSuspicious).length,
    [processes],
  )

  const tree = useMemo(() => {
    const term = filter.trim().toLowerCase()
    const base = buildTree(processes)
    return filterTree(base, term, suspiciousOnly)
  }, [processes, filter, suspiciousOnly])

  const rows = useMemo(() => flattenVisible(tree, collapsed), [tree, collapsed])

  const relatedFindings = useMemo(() => {
    if (!selected) return []
    return (results.data?.findings ?? []).filter((finding) =>
      finding.evidenceReferences.includes(`artifact:${selected.stableId}`),
    )
  }, [selected, results.data])

  const toolLabel = `${status.data?.volatilityToolName ?? ''} ${status.data?.volatilityToolVersion ?? ''}`
  const isSimulated = toolLabel.toLowerCase().includes('mock')

  function toggle(node: TreeNode) {
    const key = node.info.pid ?? -1
    setCollapsed((current) => {
      const next = new Set(current)
      if (next.has(key)) {
        next.delete(key)
      } else {
        next.add(key)
      }
      return next
    })
  }

  const hasFilters = filter.trim() !== '' || suspiciousOnly

  return (
    <div>
      <PageHeader
        eyebrow="Artifact analysis"
        title="Process Tree"
        description="Parent-child process relationships reconstructed from normalized artifacts of a completed analysis run."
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
            <label className="field-label mb-0" htmlFor="tree-run">
              Analysis run
            </label>
            <Select
              id="tree-run"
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
                  {run.deterministicScore !== null ? ` · score ${run.deterministicScore}` : ''}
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

        <div className="flex flex-wrap items-center gap-3 border-b border-line px-4 py-3">
          <label className="relative block w-full sm:w-80">
            <span className="sr-only">Filter processes</span>
            <Search className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted" aria-hidden="true" />
            <TextInput
              value={filter}
              onChange={(event) => setFilter(event.target.value)}
              placeholder="Filter by name, PID, command line…"
              className="pl-9"
              aria-label="Filter processes"
            />
          </label>
          <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-ink">
            <input
              type="checkbox"
              checked={suspiciousOnly}
              onChange={(event) => setSuspiciousOnly(event.target.checked)}
              className="h-4 w-4 rounded-sm border border-line bg-base accent-accent"
            />
            Suspicious only ({suspiciousCount})
          </label>
          {hasFilters ? (
            <Button
              size="sm"
              variant="ghost"
              onClick={() => {
                setFilter('')
                setSuspiciousOnly(false)
              }}
            >
              Clear filters
            </Button>
          ) : null}
          <span className="ml-auto font-mono text-[11px] text-muted">
            {rows.length} visible · {processes.length} total
          </span>
        </div>

        <CardBody className="p-0">
          {runs.isError ? (
            <ErrorState
              title="Could not load analysis runs"
              message={runs.error instanceof Error ? runs.error.message : 'Try again.'}
              onRetry={() => void runs.refetch()}
            />
          ) : runs.isLoading || cases.isLoading ? (
            <div className="space-y-3 p-4">
              {Array.from({ length: 5 }).map((_, index) => (
                <Skeleton key={index} className="h-10 w-full" />
              ))}
            </div>
          ) : effectiveCaseId === undefined || completedRuns.length === 0 ? (
            <EmptyState
              title={effectiveCaseId === undefined ? 'No cases in scope' : 'No completed analysis runs'}
              description={
                effectiveCaseId === undefined
                  ? 'Process trees appear after a case has a completed analysis run.'
                  : 'Run a Volatility analysis on uploaded evidence to produce process artifacts.'
              }
              icon={<GitBranch className="h-6 w-6" />}
              action={
                effectiveCaseId !== undefined ? (
                  <Link to={`/evidence?caseId=${effectiveCaseId}`}>
                    <Button size="sm" variant="primary">Open evidence</Button>
                  </Link>
                ) : undefined
              }
            />
          ) : artifacts.isError ? (
            <ErrorState
              title="Could not load process artifacts"
              message={artifacts.error instanceof Error ? artifacts.error.message : 'Try again.'}
              onRetry={() => void artifacts.refetch()}
            />
          ) : artifacts.isLoading ? (
            <div className="space-y-3 p-4">
              {Array.from({ length: 6 }).map((_, index) => (
                <Skeleton key={index} className="h-10 w-full" />
              ))}
            </div>
          ) : rows.length === 0 ? (
            <div className="px-6 py-12 text-center">
              <GitBranch className="mx-auto mb-3 h-6 w-6 text-muted" aria-hidden="true" />
              <p className="text-sm font-semibold text-ink">No processes match</p>
              <p className="mt-1 text-xs text-muted">Adjust the filter or clear “suspicious only”.</p>
            </div>
          ) : (
            <ul className="divide-y divide-line/60 py-1" aria-label="Process tree">
              {rows.map(({ node, hiddenChildren }) => {
                const info = node.info
                const key = info.pid ?? -1
                const expanded = node.hasChildren && !collapsed.has(key)
                return (
                  <li key={node.artifact.stableId}>
                    <div
                      className={cn(
                        'flex w-full flex-wrap items-center gap-x-4 gap-y-1 px-4 py-2.5 text-left transition-colors hover:bg-surface-2/70',
                        node.artifact.isSuspicious && 'bg-status-high/5',
                        selected?.stableId === node.artifact.stableId && 'bg-accent/10',
                      )}
                    >
                      <span
                        className="flex w-5 shrink-0 items-center justify-center"
                        style={{ marginLeft: `${Math.min(node.depth, 8) * 14}px` }}
                        aria-hidden="true"
                      >
                        {node.hasChildren ? (
                          <button
                            type="button"
                            onClick={() => toggle(node)}
                            aria-label={expanded ? `Collapse ${node.artifact.name}` : `Expand ${node.artifact.name}`}
                            aria-expanded={expanded}
                            className="rounded p-0.5 text-muted hover:bg-surface-2 hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-accent"
                          >
                            {expanded ? (
                              <ChevronDown className="h-3.5 w-3.5" aria-hidden="true" />
                            ) : (
                              <ChevronRight className="h-3.5 w-3.5" aria-hidden="true" />
                            )}
                          </button>
                        ) : null}
                      </span>
                      <button
                        type="button"
                        onClick={() => setSelected(node.artifact)}
                        className="flex min-w-0 flex-1 flex-wrap items-center gap-x-4 gap-y-1 text-left focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                        aria-label={`Process ${node.artifact.name} PID ${info.pid ?? 'unknown'}`}
                      >
                        <span className="w-16 shrink-0 font-mono text-xs text-muted">
                          {info.pid !== null ? `PID ${info.pid}` : 'PID ?'}
                        </span>
                        <span className="min-w-32 flex-1 truncate font-mono text-xs font-medium text-ink">
                          {node.artifact.name}
                        </span>
                        <span className="hidden max-w-48 truncate text-[11px] text-muted md:block">
                          {info.user || '—'}
                        </span>
                        <span className="font-mono text-[10px] text-muted">
                          PPID {info.ppid ?? '?'}
                        </span>
                        {hiddenChildren > 0 ? (
                          <span className="font-mono text-[10px] text-muted">
                            +{hiddenChildren} hidden
                          </span>
                        ) : null}
                        {node.artifact.isSuspicious ? (
                          <Badge tone="high">Suspicious</Badge>
                        ) : (
                          <Badge tone="neutral">Normal</Badge>
                        )}
                      </button>
                    </div>
                    {node.artifact.isSuspicious && node.artifact.indicators.length > 0 ? (
                      <p className="px-4 pb-2 pl-12 text-[11px] text-status-high">
                        Indicators: {node.artifact.indicators.join(', ')}
                      </p>
                    ) : null}
                  </li>
                )
              })}
            </ul>
          )}
        </CardBody>
      </Card>

      <Drawer
        open={selected !== null}
        onClose={() => setSelected(null)}
        title={selected?.name ?? 'Process'}
        description={selected ? `Artifact ${selected.stableId}` : undefined}
      >
        {selected ? (
          <ProcessDetails
            artifact={selected}
            findings={relatedFindings}
            findingsLoading={results.isLoading}
            runId={effectiveRunId}
          />
        ) : null}
      </Drawer>
    </div>
  )
}

function ProcessDetails({
  artifact,
  findings,
  findingsLoading,
  runId,
}: {
  artifact: NormalizedArtifact
  findings: AdvisoryFinding[]
  findingsLoading: boolean
  runId: number | undefined
}) {
  const info = parseProcess(artifact)
  return (
    <div className="space-y-4 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        {artifact.isSuspicious ? <Badge tone="high">Suspicious</Badge> : <Badge tone="neutral">Normal</Badge>}
        {artifact.occurredAtUtc ? (
          <span className="text-[11px] text-muted">{formatDateTime(artifact.occurredAtUtc)}</span>
        ) : null}
      </div>

      <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1.5 text-xs">
        <dt className="text-muted">PID</dt>
        <dd className="font-mono text-ink">{info.pid ?? '—'}</dd>
        <dt className="text-muted">PPID</dt>
        <dd className="font-mono text-ink">{info.ppid ?? '—'}</dd>
        <dt className="text-muted">Image</dt>
        <dd className="break-all font-mono text-ink">{info.imagePath || artifact.name}</dd>
        <dt className="text-muted">User</dt>
        <dd className="text-ink">{info.user || '—'}</dd>
        <dt className="text-muted">Command line</dt>
        <dd className="break-all font-mono text-ink">{info.commandLine || '—'}</dd>
        <dt className="text-muted">Stable ID</dt>
        <dd className="font-mono text-ink">{artifact.stableId}</dd>
      </dl>

      {artifact.indicators.length > 0 ? (
        <div>
          <p className="text-xs font-semibold uppercase tracking-wide text-muted">Indicators</p>
          <div className="mt-1.5 flex flex-wrap gap-1.5">
            {artifact.indicators.map((indicator) => (
              <Badge key={indicator} tone="high">{indicator}</Badge>
            ))}
          </div>
        </div>
      ) : null}

      <div>
        <p className="text-xs font-semibold uppercase tracking-wide text-muted">
          Related findings ({findings.length})
        </p>
        {findingsLoading ? (
          <Skeleton className="mt-2 h-10 w-full" />
        ) : findings.length === 0 ? (
          <p className="mt-1.5 text-xs text-muted">
            No findings cite this artifact. Suspicious artifacts usually produce advisory findings after AI correlation.
          </p>
        ) : (
          <ul className="mt-1.5 space-y-2">
            {findings.map((finding) => (
              <li key={finding.findingId} className="rounded border border-line bg-surface-2/60 px-3 py-2">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge tone={findingSeverityTones[finding.severity]}>
                    {findingSeverityLabels[finding.severity]}
                  </Badge>
                  <Badge tone={verificationStatusTones[finding.verificationStatus]}>
                    {verificationStatusLabels[finding.verificationStatus]}
                  </Badge>
                </div>
                <p className="mt-1 text-xs font-medium text-ink">{truncate(finding.title, 120)}</p>
                {runId !== undefined ? (
                  <Link
                    to={`/analysis-runs/${runId}`}
                    className="mt-1 inline-block text-[11px] font-medium text-accent hover:underline"
                  >
                    Open run results
                  </Link>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  )
}
