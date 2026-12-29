/**
 * Upload policy and resumable-session persistence for the Evidence screen.
 *
 * The browser never computes or stores the integrity hash. SHA-256 is computed by the API while it
 * streams the accepted bytes to disk. These helpers only mirror the non-secret size/extension
 * limits from ASSUMPTIONS.md item 13 and persist the server session id needed to resume.
 */

export const DEFAULT_CHUNK_SIZE_BYTES = 4 * 1024 * 1024
export const MAX_CHUNK_SIZE_BYTES = 8 * 1024 * 1024
export const DEFAULT_ALLOWED_EXTENSIONS = ['.raw', '.vmem', '.dmp', '.mem'] as const

const STORAGE_PREFIX = 'forensiq.evidence.upload.'

export type UploadPhase = 'uploading' | 'failed' | 'completed'

export interface ResumableUploadState {
  key: string
  caseId: number
  fileName: string
  sizeBytes: number
  chunkSizeBytes: number
  totalChunks: number
  sessionId: number
  evidenceId: number
  expiresAtUtc: string
  receivedBytes: number
  receivedChunks: number[]
  phase: UploadPhase
  lastError: string | null
}

export interface UploadPolicy {
  chunkSizeBytes: number
  allowedExtensions: string[]
}

function readPositiveEnvInt(value: string | undefined, fallback: number, maximum: number): number {
  const parsed = Number(value)
  return Number.isInteger(parsed) && parsed > 0 && parsed <= maximum ? parsed : fallback
}

/** Build-time mirror of the server upload limits; no secret or production value is embedded. */
export function getUploadPolicy(env: ImportMetaEnv = import.meta.env): UploadPolicy {
  const configured = (env.VITE_EVIDENCE_ALLOWED_EXTENSIONS as string | undefined)
    ?.split(',')
    .map((extension) => extension.trim().toLowerCase())
    .filter((extension) => extension.startsWith('.') && /^\.[a-z0-9]+$/.test(extension))

  return {
    chunkSizeBytes: readPositiveEnvInt(
      env.VITE_EVIDENCE_CHUNK_SIZE_BYTES as string | undefined,
      DEFAULT_CHUNK_SIZE_BYTES,
      MAX_CHUNK_SIZE_BYTES,
    ),
    allowedExtensions: configured && configured.length > 0 ? configured : [...DEFAULT_ALLOWED_EXTENSIONS],
  }
}

export function normalizeExtension(fileName: string): string {
  const dot = fileName.lastIndexOf('.')
  return dot < 0 ? '' : fileName.slice(dot).toLowerCase()
}

export function validateEvidenceFile(file: File, policy: UploadPolicy): string | null {
  if (file.size <= 0) {
    return 'The selected file is empty.'
  }
  if (!policy.allowedExtensions.includes(normalizeExtension(file.name))) {
    return `Unsupported file type. Use ${policy.allowedExtensions.join(', ')}.`
  }
  return null
}

export function calculateChunks(sizeBytes: number, chunkSizeBytes: number): number {
  if (sizeBytes <= 0 || chunkSizeBytes <= 0) {
    return 0
  }
  return Math.ceil(sizeBytes / chunkSizeBytes)
}

export function expectedChunkSize(
  sizeBytes: number,
  chunkSizeBytes: number,
  index: number,
  totalChunks: number,
): number {
  if (index < 0 || index >= totalChunks) {
    return 0
  }
  return index === totalChunks - 1
    ? sizeBytes - chunkSizeBytes * (totalChunks - 1)
    : chunkSizeBytes
}

export function uploadKey(caseId: number, fileName: string, sizeBytes: number): string {
  return `${caseId}|${fileName}|${sizeBytes}`
}

function storageKey(key: string): string {
  return `${STORAGE_PREFIX}${key}`
}

export function saveUploadState(state: ResumableUploadState): void {
  try {
    window.localStorage.setItem(storageKey(state.key), JSON.stringify(state))
  } catch {
    // Storage can be unavailable in private browsing. The in-memory session still resumes until reload.
  }
}

export function loadUploadStates(): ResumableUploadState[] {
  try {
    const states: ResumableUploadState[] = []
    for (let index = 0; index < window.localStorage.length; index += 1) {
      const key = window.localStorage.key(index)
      if (!key?.startsWith(STORAGE_PREFIX)) {
        continue
      }
      const parsed: unknown = JSON.parse(window.localStorage.getItem(key) ?? 'null')
      if (parsed && typeof parsed === 'object' && 'sessionId' in parsed && 'key' in parsed) {
        const state = parsed as ResumableUploadState
        states.push({
          ...state,
          receivedBytes: state.receivedBytes ?? 0,
          receivedChunks: state.receivedChunks ?? [],
        })
      }
    }
    return states.filter((state) => state.phase !== 'completed').sort((a, b) => b.sessionId - a.sessionId)
  } catch {
    return []
  }
}

export function clearUploadState(key: string): void {
  try {
    window.localStorage.removeItem(storageKey(key))
  } catch {
    // Nothing else to do; the server session remains authoritative.
  }
}

/** Next server-authoritative chunk index. Never increments a local counter without a chunk response. */
export function nextChunkIndex(receivedChunks: number[]): number {
  if (receivedChunks.length === 0) {
    return 0
  }
  const sorted = [...new Set(receivedChunks)].sort((a, b) => a - b)
  for (let index = 0; index < sorted.length; index += 1) {
    if (sorted[index] !== index) {
      return index
    }
  }
  return sorted.length
}
