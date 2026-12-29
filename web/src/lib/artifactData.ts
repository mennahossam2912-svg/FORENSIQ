/**
 * Tolerant parser for NormalizedArtifact.dataJson.
 *
 * Current runs store `{ "indicators": [...], "data": {...} }`; artifacts produced by
 * older pipeline versions store a flat object. Both shapes are accepted, and common
 * field aliases (ppid/parentPid, path/imagePath) are resolved by the callers.
 */
export interface ArtifactPayload {
  indicators: string[]
  data: Record<string, unknown>
}

export function parseArtifactPayload(dataJson: string): ArtifactPayload {
  try {
    const parsed = JSON.parse(dataJson) as Record<string, unknown>
    if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
      return { indicators: [], data: {} }
    }

    const indicators = Array.isArray(parsed.indicators)
      ? parsed.indicators.filter((item): item is string => typeof item === 'string')
      : []

    const nested = parsed.data
    const data =
      nested !== null && typeof nested === 'object' && !Array.isArray(nested)
        ? (nested as Record<string, unknown>)
        : parsed

    return { indicators, data }
  } catch {
    return { indicators: [], data: {} }
  }
}

export function payloadString(data: Record<string, unknown>, ...keys: string[]): string {
  for (const key of keys) {
    const value = data[key]
    if (typeof value === 'string' && value !== '') return value
  }
  return ''
}

export function payloadNumber(data: Record<string, unknown>, ...keys: string[]): number | null {
  for (const key of keys) {
    const value = data[key]
    if (typeof value === 'number' && Number.isFinite(value)) return value
  }
  return null
}

/** "artifact:<stableId>" reference → stableId, or null for other reference kinds. */
export function artifactRefStableId(reference: string): string | null {
  return reference.startsWith('artifact:') ? reference.slice('artifact:'.length) : null
}
