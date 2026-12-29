const dateTimeFormatter = new Intl.DateTimeFormat(undefined, {
  year: 'numeric',
  month: 'short',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
})

const dateFormatter = new Intl.DateTimeFormat(undefined, {
  year: 'numeric',
  month: 'short',
  day: '2-digit',
})

const relativeFormatter = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' })

export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : dateTimeFormatter.format(date)
}

export function formatDate(value: string | null | undefined): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '—' : dateFormatter.format(date)
}

export function formatRelativeTime(value: string | null | undefined, now = Date.now()): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  if (Number.isNaN(date.getTime())) {
    return '—'
  }

  const seconds = Math.round((date.getTime() - now) / 1000)
  const absolute = Math.abs(seconds)

  if (absolute < 60) {
    return relativeFormatter.format(Math.round(seconds), 'second')
  }
  if (absolute < 3600) {
    return relativeFormatter.format(Math.round(seconds / 60), 'minute')
  }
  if (absolute < 86_400) {
    return relativeFormatter.format(Math.round(seconds / 3600), 'hour')
  }
  if (absolute < 2_592_000) {
    return relativeFormatter.format(Math.round(seconds / 86_400), 'day')
  }
  if (absolute < 31_536_000) {
    return relativeFormatter.format(Math.round(seconds / 2_592_000), 'month')
  }
  return relativeFormatter.format(Math.round(seconds / 31_536_000), 'year')
}

export function formatToday(): string {
  return new Intl.DateTimeFormat(undefined, {
    weekday: 'long',
    year: 'numeric',
    month: 'long',
    day: 'numeric',
  }).format(new Date())
}

export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('')
}

export function formatBytes(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes < 0) {
    return '—'
  }
  if (bytes < 1024) {
    return `${bytes} B`
  }
  const units = ['KB', 'MB', 'GB', 'TB']
  let value = bytes / 1024
  let unit = 0
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024
    unit += 1
  }
  return `${value.toFixed(value >= 100 ? 0 : 1)} ${units[unit]}`
}

/** Truncate an untrusted forensic string for table display; the full value stays available. */
export function truncate(value: string, max = 80): string {
  return value.length > max ? `${value.slice(0, max - 1)}…` : value
}

/** Extract a readable message from a JSON details string without trusting its markup. */
export function summarizeDetails(detailsJson: string | null): string | null {
  if (!detailsJson) {
    return null
  }

  try {
    const parsed: unknown = JSON.parse(detailsJson)
    if (parsed && typeof parsed === 'object') {
      return Object.entries(parsed as Record<string, unknown>)
        .map(([key, value]) => `${key}: ${String(value)}`)
        .join(' · ')
    }
    return String(parsed)
  } catch {
    return detailsJson
  }
}
