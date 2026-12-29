/* oxlint-disable react/only-export-components */
import { createContext, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'

export type Theme = 'dark' | 'light'

const STORAGE_KEY = 'forensiq.theme'
const USER_KEY = 'forensiq.theme.user'

interface ThemeContextValue {
  theme: Theme
  setTheme: (theme: Theme) => void
  toggleTheme: () => void
}

const ThemeContext = createContext<ThemeContextValue | null>(null)

function keyFor(userKey?: string | null): string {
  return userKey ? `${STORAGE_KEY}.${userKey}` : STORAGE_KEY
}

function readStoredTheme(userKey?: string | null): Theme {
  try {
    const scoped = window.localStorage.getItem(keyFor(userKey))
    if (scoped === 'light' || scoped === 'dark') return scoped
    // Only anonymous/device scope falls back to legacy key; per-user preference defaults to dark.
    if (!userKey) {
      const legacy = window.localStorage.getItem(STORAGE_KEY)
      return legacy === 'light' ? 'light' : 'dark'
    }
    return 'dark'
  } catch {
    return 'dark'
  }
}

/** Applied before React renders so the first paint already uses the saved theme. */
export function applyStoredTheme(): void {
  try {
    const userKey = window.localStorage.getItem(USER_KEY)
    document.documentElement.dataset.theme = readStoredTheme(userKey)
  } catch {
    document.documentElement.dataset.theme = 'dark'
  }
}

export function setThemeUser(userKey: string | null): void {
  try {
    if (userKey) window.localStorage.setItem(USER_KEY, userKey)
    else window.localStorage.removeItem(USER_KEY)
  } catch {
    // ignore
  }
}

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [userKey, setUserKey] = useState<string | null>(() => {
    try {
      return window.localStorage.getItem(USER_KEY)
    } catch {
      return null
    }
  })
  const [theme, setThemeState] = useState<Theme>(() => readStoredTheme(userKey))

  useEffect(() => {
    function onUser(event: Event) {
      const nextUser = (event as CustomEvent<string | null>).detail ?? null
      setUserKey(nextUser)
      setThemeState(readStoredTheme(nextUser))
    }
    window.addEventListener('forensiq:theme-user', onUser as EventListener)
    return () => window.removeEventListener('forensiq:theme-user', onUser as EventListener)
  }, [])

  useEffect(() => {
    document.documentElement.dataset.theme = theme
    try {
      window.localStorage.setItem(keyFor(userKey), theme)
      // Keep legacy key in sync for pre-auth first paint.
      window.localStorage.setItem(STORAGE_KEY, theme)
    } catch {
      // Theme persistence is a convenience; failing storage must not break the UI.
    }
  }, [theme, userKey])

  const value = useMemo<ThemeContextValue>(
    () => ({
      theme,
      setTheme: setThemeState,
      toggleTheme: () => setThemeState((current) => (current === 'dark' ? 'light' : 'dark')),
    }),
    [theme],
  )

  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>
}

export function useTheme(): ThemeContextValue {
  const context = useContext(ThemeContext)
  if (!context) {
    throw new Error('useTheme must be used inside ThemeProvider.')
  }
  return context
}

export const THEME_STORAGE_KEY = STORAGE_KEY

