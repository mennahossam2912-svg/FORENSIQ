import type { AccessTokenResponse, ProblemDetails } from '../types/api'
import { firstFieldError } from '../types/api'

export const API_BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '/api/v1'

export const CSRF_STORAGE_KEY = 'forensiq.csrf'
export const CSRF_COOKIE_NAME = 'forensiq_csrf'
export const CSRF_HEADER = 'X-CSRF-Token'

/** Error thrown for any non-success API response. `problem` is the parsed RFC 7807 body. */
export class ApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetails

  constructor(status: number, problem?: ProblemDetails, fallbackMessage?: string) {
    const detail =
      firstFieldError(problem) ??
      problem?.detail ??
      problem?.title ??
      fallbackMessage ??
      `Request failed with status ${status}.`

    super(detail)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }

  /** True for 404s where the server intentionally hides existence (non-member or unassigned). */
  get isNotFound(): boolean {
    return this.status === 404
  }

  get isConflict(): boolean {
    return this.status === 409
  }

  get isForbidden(): boolean {
    return this.status === 403
  }

  get isRateLimited(): boolean {
    return this.status === 429
  }
}

interface SessionState {
  accessToken: string | null
  csrfToken: string | null
}

const session: SessionState = {
  accessToken: null,
  csrfToken: readStoredCsrf(),
}

let refreshInFlight: Promise<AccessTokenResponse | null> | null = null
const authExpiredListeners = new Set<() => void>()

function readStoredCsrf(): string | null {
  try {
    return window.localStorage.getItem(CSRF_STORAGE_KEY)
  } catch {
    return null
  }
}

function storeCsrf(token: string | null): void {
  try {
    if (token) {
      window.localStorage.setItem(CSRF_STORAGE_KEY, token)
    } else {
      window.localStorage.removeItem(CSRF_STORAGE_KEY)
    }
  } catch {
    // Private-mode storage failures must not break authentication; the token is only needed
    // for a reload, and the in-memory copy still covers the current page.
  }
}

export function setAccessToken(token: string | null): void {
  session.accessToken = token
}

export function setCsrfToken(token: string | null): void {
  session.csrfToken = token
  storeCsrf(token)
}

export function getAccessToken(): string | null {
  return session.accessToken
}

export function getCsrfToken(): string | null {
  return session.csrfToken
}

export function clearSession(): void {
  session.accessToken = null
  session.csrfToken = null
  storeCsrf(null)
}

export function onAuthExpired(listener: () => void): () => void {
  authExpiredListeners.add(listener)
  return () => authExpiredListeners.delete(listener)
}

function notifyAuthExpired(): void {
  clearSession()
  for (const listener of authExpiredListeners) {
    listener()
  }
}

function csrfHeader(): Record<string, string> {
  return session.csrfToken ? { [CSRF_HEADER]: session.csrfToken } : {}
}

async function parseProblem(response: Response): Promise<ProblemDetails | undefined> {
  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('json')) {
    return undefined
  }

  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return undefined
  }
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  signal?: AbortSignal
  /** Send the access token when present (default true). */
  authenticated?: boolean
  /** Do not try to refresh on 401 (used by auth endpoints themselves). */
  noRefresh?: boolean
  /** Binary responses such as evidence downloads. */
  responseType?: 'json' | 'blob'
}

function requestBody(body: unknown): { body?: BodyInit; json: boolean } {
  if (body === undefined) {
    return { body: undefined, json: false }
  }
  if (typeof FormData !== 'undefined' && body instanceof FormData) {
    return { body, json: false }
  }
  return { body: JSON.stringify(body), json: true }
}

async function send<T>(path: string, options: RequestOptions): Promise<T> {
  const headers = new Headers()
  headers.set('Accept', options.responseType === 'blob' ? 'application/octet-stream' : 'application/json')

  const prepared = requestBody(options.body)
  if (prepared.json) {
    headers.set('Content-Type', 'application/json')
  }

  if (options.authenticated !== false && session.accessToken) {
    headers.set('Authorization', `Bearer ${session.accessToken}`)
  }

  const response = await fetch(`${API_BASE}${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: prepared.body,
    credentials: 'include',
    signal: options.signal,
  })

  if (response.status === 204) {
    return undefined as T
  }

  if (!response.ok) {
    throw new ApiError(response.status, await parseProblem(response))
  }

  if (options.responseType === 'blob') {
    return (await response.blob()) as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('json')) {
    return undefined as T
  }

  return (await response.json()) as T
}

/**
 * Refresh the access token using the HttpOnly refresh cookie and the stored double-submit CSRF
 * token. Concurrent callers share one request so a page load with several queries rotates the
 * refresh token exactly once.
 */
export function refreshAccessToken(): Promise<AccessTokenResponse | null> {
  if (refreshInFlight) {
    return refreshInFlight
  }

  refreshInFlight = (async () => {
    try {
      const response = await fetch(`${API_BASE}/auth/refresh`, {
        method: 'POST',
        headers: { Accept: 'application/json', ...csrfHeader() },
        credentials: 'include',
      })

      if (!response.ok) {
        notifyAuthExpired()
        return null
      }

      const data = (await response.json()) as AccessTokenResponse

      setAccessToken(data.accessToken)
      setCsrfToken(data.csrfToken)
      return data
    } catch {
      notifyAuthExpired()
      return null
    } finally {
      refreshInFlight = null
    }
  })()

  return refreshInFlight
}

/** Authenticated request with one transparent refresh-and-retry on 401. */
export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  try {
    return await send<T>(path, options)
  } catch (error) {
    const canRetry =
      error instanceof ApiError &&
      error.status === 401 &&
      options.authenticated !== false &&
      !options.noRefresh

    if (!canRetry) {
      throw error
    }

    const refreshed = await refreshAccessToken()
    if (!refreshed) {
      throw error
    }

    return send<T>(path, { ...options, noRefresh: true })
  }
}

/** Anonymous request with the CSRF header (refresh/logout only). */
export async function authRequest<T>(
  path: string,
  options: Omit<RequestOptions, 'authenticated'> = {},
): Promise<T> {
  const headers = new Headers()
  headers.set('Accept', 'application/json')
  if (options.body !== undefined) {
    headers.set('Content-Type', 'application/json')
  }
  for (const [name, value] of Object.entries(csrfHeader())) {
    headers.set(name, value)
  }

  const response = await fetch(`${API_BASE}${path}`, {
    method: options.method ?? 'POST',
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
    credentials: 'include',
    signal: options.signal,
  })

  if (response.status === 204) {
    return undefined as T
  }

  if (!response.ok) {
    throw new ApiError(response.status, await parseProblem(response))
  }

  const contentType = response.headers.get('content-type') ?? ''
  return contentType.includes('json') ? ((await response.json()) as T) : (undefined as T)
}

/** Build a query string, skipping empty values. */
export function toQuery(
  params: Record<string, string | number | boolean | undefined | null>,
): string {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === '') {
      continue
    }
    search.set(key, String(value))
  }
  const query = search.toString()
  return query ? `?${query}` : ''
}


