/* oxlint-disable react/only-export-components */
import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import type { AccessTokenResponse, AuthenticatedUser } from '../types/api'
import {
  ApiError,
  apiRequest,
  authRequest,
  clearSession,
  onAuthExpired,
  refreshAccessToken,
  setAccessToken,
  setCsrfToken,
} from '../lib/http'
import { setThemeUser } from '../theme/ThemeProvider'

type AuthStatus = 'loading' | 'authenticated' | 'anonymous'

interface LoginInput {
  email: string
  password: string
  rememberMe: boolean
}

interface AuthContextValue {
  status: AuthStatus
  user: AuthenticatedUser | null
  login: (input: LoginInput) => Promise<AuthenticatedUser>
  logout: () => Promise<void>
  /** Re-run the cookie refresh; used after email verification or a manual retry. */
  restore: () => Promise<void>
}

const AuthContext = createContext<AuthContextValue | null>(null)

function announceThemeUser(userId: number | null) {
  const key = userId === null ? null : String(userId)
  setThemeUser(key)
  window.dispatchEvent(new CustomEvent<string | null>('forensiq:theme-user', { detail: key }))
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<AuthenticatedUser | null>(null)

  const applySession = useCallback((session: AccessTokenResponse) => {
    setAccessToken(session.accessToken)
    setCsrfToken(session.csrfToken)
    setUser(session.user)
    setStatus('authenticated')
    announceThemeUser(session.user.id)
  }, [])

  const restore = useCallback(async () => {
    // Only the CSRF token can survive a reload; the HttpOnly refresh cookie is presented by the
    // browser. If either is missing, refresh fails safely and the app stays anonymous.
    const session = await refreshAccessToken()
    if (session) {
      applySession(session)
    } else {
      setUser(null)
      setStatus('anonymous')
      announceThemeUser(null)
    }
  }, [applySession])

  useEffect(() => {
    let cancelled = false

    void (async () => {
      const session = await refreshAccessToken()
      if (cancelled) {
        return
      }
      if (session) {
        applySession(session)
      } else {
        setStatus('anonymous')
      }
    })()

    return () => {
      cancelled = true
    }
  }, [applySession])

  useEffect(
    () =>
      onAuthExpired(() => {
        setUser(null)
        setStatus('anonymous')
        announceThemeUser(null)
      }),
    [],
  )

  const login = useCallback(
    async (input: LoginInput) => {
      const session = await apiRequest<AccessTokenResponse>('/auth/login', {
        method: 'POST',
        body: input,
        authenticated: false,
        noRefresh: true,
      })
      applySession(session)
      return session.user
    },
    [applySession],
  )

  const logout = useCallback(async () => {
    try {
      await authRequest<void>('/auth/logout', { method: 'POST' })
    } catch (error) {
      // Logout is idempotent server-side; a network/CSRF failure must still clear local state.
      if (!(error instanceof ApiError)) {
        throw error
      }
    } finally {
      clearSession()
      setUser(null)
      setStatus('anonymous')
      announceThemeUser(null)
    }
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({ status, user, login, logout, restore }),
    [status, user, login, logout, restore],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used inside AuthProvider.')
  }
  return context
}

