import { useEffect, useRef, useState } from 'react'
import type { FocusEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Bell, ChevronDown, FileText, FolderOpen, LogOut, Menu, Search, User } from 'lucide-react'
import { useAuth } from '../../auth/AuthProvider'
import { notificationsApi } from '../../api/notifications'
import { searchApi } from '../../api/search'
import { Avatar } from '../ui/Avatar'
import { ThemeToggle } from '../ui/ThemeToggle'
import { Tooltip } from '../ui/Tooltip'
import type { SearchResults } from '../../types/api'

interface Crumb {
  label: string
  to?: string
}

function breadcrumbsFor(pathname: string): Crumb[] {
  if (pathname === '/dashboard') return [{ label: 'Dashboard' }]
  if (pathname === '/cases') return [{ label: 'Cases' }]
  if (pathname === '/cases/new') return [{ label: 'Cases', to: '/cases' }, { label: 'New case' }]
  const assign = /^\/cases\/(\d+)\/assign$/.exec(pathname)
  if (assign) return [{ label: 'Cases', to: '/cases' }, { label: `Case #${assign[1]}`, to: `/cases/${assign[1]}` }, { label: 'Assign investigator' }]
  const detail = /^\/cases\/(\d+)$/.exec(pathname)
  if (detail) return [{ label: 'Cases', to: '/cases' }, { label: `Case #${detail[1]}` }]
  if (pathname === '/evidence') return [{ label: 'Evidence' }]
  if (pathname === '/evidence/upload') return [{ label: 'Evidence', to: '/evidence' }, { label: 'Manual upload' }]
  const evidenceDetail = /^\/evidence\/(\d+)$/.exec(pathname)
  if (evidenceDetail) return [{ label: 'Evidence', to: '/evidence' }, { label: `EVO-${evidenceDetail[1]}` }]
  if (pathname === '/investigations') return [{ label: 'Investigations' }]
  const runDetail = /^\/analysis-runs\/(\d+)$/.exec(pathname)
  if (runDetail) return [{ label: 'Investigations', to: '/investigations' }, { label: `RUN-${runDetail[1]}` }]
  if (pathname === '/findings') return [{ label: 'Findings' }]
  if (pathname === '/reports') return [{ label: 'Reports' }]
  if (pathname === '/process-tree') return [{ label: 'Process Tree' }]
  if (pathname === '/correlation') return [{ label: 'Correlation Graph' }]
  if (pathname === '/timeline') return [{ label: 'Incident Timeline' }]
  if (pathname === '/ai-investigation') return [{ label: 'AI Investigation' }]
  if (pathname === '/activity') return [{ label: 'Activity History' }]
  if (pathname === '/notifications') return [{ label: 'Notifications' }]
  if (pathname === '/settings') return [{ label: 'Settings' }]
  return [{ label: 'ForensIQ' }]
}

export function TopBar() {
  const { user, logout } = useAuth()
  const location = useLocation()
  const navigate = useNavigate()
  const [openPath, setOpenPath] = useState<string | null>(null)
  const menuRef = useRef<HTMLDivElement>(null)
  const [searchText, setSearchText] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [searchOpen, setSearchOpen] = useState(false)
  const searchRef = useRef<HTMLDivElement>(null)
  const crumbs = breadcrumbsFor(location.pathname)
  const menuOpen = openPath === location.pathname

  useEffect(() => {
    const handle = window.setTimeout(() => setDebouncedSearch(searchText.trim()), 300)
    return () => window.clearTimeout(handle)
  }, [searchText])

  // Reset the search box whenever the route changes (render-phase adjustment).
  const [prevPath, setPrevPath] = useState(location.pathname)
  if (prevPath !== location.pathname) {
    setPrevPath(location.pathname)
    setSearchText('')
    setSearchOpen(false)
  }

  const results = useQuery({
    queryKey: ['global-search', debouncedSearch],
    queryFn: ({ signal }) => searchApi.search(debouncedSearch, 4, signal),
    enabled: debouncedSearch.length >= 2,
    staleTime: 15_000,
  })
  const hasResults =
    results.data !== undefined &&
    (results.data.cases.length > 0 ||
      results.data.evidence.length > 0 ||
      results.data.findings.length > 0 ||
      results.data.runs.length > 0 ||
      results.data.notifications.length > 0)

  const unread = useQuery({
    queryKey: ['notifications', 'unread-count'],
    queryFn: ({ signal }) => notificationsApi.unreadCount(signal),
    refetchInterval: 60_000,
  })
  const unreadCount = unread.data?.count ?? 0

  function closeMenu() { setOpenPath(null) }
  function toggleMenu() { setOpenPath((current) => (current === location.pathname ? null : location.pathname)) }
  function handleBlur(event: FocusEvent<HTMLDivElement>) {
    if (!menuRef.current?.contains(event.relatedTarget as Node | null)) closeMenu()
  }
  async function handleSignOut() {
    closeMenu()
    await logout()
    navigate('/login', { replace: true })
  }

  return (
    <header className="flex h-14 items-center gap-3 border-b border-line bg-surface px-4 sm:px-6">
      <button type="button" className="rounded p-1.5 text-muted hover:bg-surface-2 hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent lg:hidden" aria-label="Open navigation" onClick={() => document.dispatchEvent(new CustomEvent('forensiq:open-nav'))}>
        <Menu className="h-4 w-4" aria-hidden="true" />
      </button>
      <nav aria-label="Breadcrumb" className="min-w-0 flex-1">
        <ol className="flex items-center gap-1.5 truncate text-xs">
          {crumbs.map((crumb, index) => (
            <li key={`${crumb.label}-${index}`} className="flex items-center gap-1.5">
              {index > 0 ? <span aria-hidden="true" className="text-muted/60">/</span> : null}
              {crumb.to ? <Link to={crumb.to} className="truncate rounded text-muted hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent">{crumb.label}</Link> : <span className="truncate font-medium text-ink" aria-current="page">{crumb.label}</span>}
            </li>
          ))}
        </ol>
      </nav>
      <div className="hidden items-center gap-2 md:flex">
        <div
          className="relative"
          ref={searchRef}
          onBlur={(event: FocusEvent<HTMLDivElement>) => {
            if (!searchRef.current?.contains(event.relatedTarget as Node | null)) {
              setSearchOpen(false)
            }
          }}
        >
          <label className="relative block w-56" htmlFor="global-search">
            <span className="sr-only">Global search</span>
            <Search className="pointer-events-none absolute left-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-muted" aria-hidden="true" />
            <input
              id="global-search"
              type="search"
              value={searchText}
              onChange={(event) => {
                setSearchText(event.target.value)
                setSearchOpen(true)
              }}
              onFocus={() => setSearchOpen(true)}
              onKeyDown={(event) => {
                if (event.key === 'Escape') {
                  setSearchOpen(false)
                  ;(event.target as HTMLInputElement).blur()
                }
              }}
              placeholder="Search cases, evidence, findings…"
              aria-label="Global search"
              aria-expanded={searchOpen}
              className="h-8 w-full rounded border border-line bg-base pl-8 pr-2 text-xs text-ink placeholder:text-muted/70 focus:border-accent focus:outline-none"
            />
          </label>
          {searchOpen && debouncedSearch.length >= 2 ? (
            <div className="absolute right-0 top-full z-40 mt-1 w-96 max-w-[90vw] rounded-md border border-line bg-surface shadow-panel">
              {results.isLoading ? (
                <p className="px-3 py-2.5 text-xs text-muted">Searching…</p>
              ) : results.isError ? (
                <p className="px-3 py-2.5 text-xs text-status-critical">
                  {results.error instanceof Error ? results.error.message : 'Search failed.'}
                </p>
              ) : !hasResults ? (
                <p className="px-3 py-2.5 text-xs text-muted">No results for “{debouncedSearch}”.</p>
              ) : (
                <SearchResultsList
                  results={results.data!}
                  onSelect={() => {
                    setSearchOpen(false)
                    setSearchText('')
                  }}
                />
              )}
            </div>
          ) : null}
        </div>
        <Tooltip label="Notifications" side="top">
          <Link
            to="/notifications"
            aria-label={unreadCount > 0 ? `Notifications - ${unreadCount} unread` : 'Notifications'}
            className="relative rounded border border-line bg-base p-1.5 text-muted hover:bg-surface-2 hover:text-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
          >
            <Bell className="h-4 w-4" aria-hidden="true" />
            {unreadCount > 0 ? (
              <span className="absolute -right-1.5 -top-1.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-accent px-1 text-[9px] font-bold text-white">
                {unreadCount > 99 ? '99+' : unreadCount}
              </span>
            ) : null}
          </Link>
        </Tooltip>
      </div>
      <div className="relative" ref={menuRef} onBlur={handleBlur}>
        <button type="button" onClick={toggleMenu} aria-haspopup="menu" aria-expanded={menuOpen} className="flex items-center gap-2 rounded px-1.5 py-1 hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent">
          <Avatar name={user?.name ?? 'User'} size="sm" />
          <span className="hidden max-w-36 truncate text-xs font-medium text-ink sm:block">{user?.name}</span>
          <ChevronDown className="h-3.5 w-3.5 text-muted" aria-hidden="true" />
        </button>
        {menuOpen ? (
          <div role="menu" className="absolute right-0 top-full z-40 mt-1 w-64 rounded-md border border-line bg-surface p-1.5 shadow-panel">
            <div className="border-b border-line px-2 py-2">
              <p className="truncate text-sm font-semibold text-ink">{user?.name}</p>
              <p className="truncate text-xs text-muted">{user?.email}</p>
            </div>
            <div className="py-1">
              <Link
                to="/settings"
                role="menuitem"
                onClick={closeMenu}
                className="flex items-center gap-2 rounded px-2 py-1.5 text-sm text-ink hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
              >
                <User className="h-4 w-4 text-muted" aria-hidden="true" />
                Profile settings
              </Link>
              <ThemeToggle />
              <button type="button" role="menuitem" onClick={() => void handleSignOut()} className="flex w-full items-center gap-2 rounded px-2 py-1.5 text-left text-sm text-ink hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent">
                <LogOut className="h-4 w-4 text-muted" aria-hidden="true" />
                Sign out
              </button>
            </div>
          </div>
        ) : null}
      </div>
    </header>
  )
}

function SearchResultsList({
  results,
  onSelect,
}: {
  results: SearchResults
  onSelect: () => void
}) {
  const navigate = useNavigate()

  function go(to: string) {
    onSelect()
    navigate(to)
  }

  const groups: { label: string; items: { key: string; title: string; sub: string; to: string; icon: React.ReactNode }[] }[] = [
    {
      label: 'Cases',
      items: results.cases.map((item) => ({
        key: `case-${item.id}`,
        title: `${item.caseNumber} — ${item.title}`,
        sub: item.caseNumber,
        to: `/cases/${item.id}`,
        icon: <FolderOpen className="h-3.5 w-3.5" aria-hidden="true" />,
      })),
    },
    {
      label: 'Evidence',
      items: results.evidence.map((item) => ({
        key: `evidence-${item.id}`,
        title: item.fileName,
        sub: `EVO-${item.id} · case ${item.caseId}`,
        to: `/evidence/${item.id}`,
        icon: <FileText className="h-3.5 w-3.5" aria-hidden="true" />,
      })),
    },
    {
      label: 'Findings',
      items: results.findings.map((item) => ({
        key: `finding-${item.id}`,
        title: item.title,
        sub: item.analysisRunId !== null ? `RUN-${item.analysisRunId}` : `case ${item.caseId}`,
        to: item.analysisRunId !== null ? `/analysis-runs/${item.analysisRunId}` : '/findings',
        icon: <FileText className="h-3.5 w-3.5" aria-hidden="true" />,
      })),
    },
    {
      label: 'Analysis runs',
      items: results.runs.map((item) => ({
        key: `run-${item.id}`,
        title: `RUN-${item.id} · ${item.evidenceFileName}`,
        sub: `case ${item.caseId}`,
        to: `/analysis-runs/${item.id}`,
        icon: <FileText className="h-3.5 w-3.5" aria-hidden="true" />,
      })),
    },
    {
      label: 'Notifications',
      items: results.notifications.map((item) => ({
        key: `notification-${item.id}`,
        title: item.title,
        sub: 'Notification',
        to: '/notifications',
        icon: <Bell className="h-3.5 w-3.5" aria-hidden="true" />,
      })),
    },
  ].filter((group) => group.items.length > 0)

  return (
    <div className="max-h-96 overflow-y-auto py-1">
      {groups.map((group) => (
        <div key={group.label}>
          <p className="px-3 pb-0.5 pt-2 text-[10px] font-semibold uppercase tracking-wide text-muted">
            {group.label}
          </p>
          {group.items.map((item) => (
            <button
              key={item.key}
              type="button"
              onMouseDown={(event) => event.preventDefault()}
              onClick={() => go(item.to)}
              className="flex w-full items-center gap-2.5 px-3 py-1.5 text-left hover:bg-surface-2 focus-visible:outline focus-visible:outline-2 focus-visible:outline-accent"
            >
              <span className="shrink-0 text-muted">{item.icon}</span>
              <span className="min-w-0">
                <span className="block truncate text-xs font-medium text-ink">{item.title}</span>
                <span className="block truncate text-[10px] text-muted">{item.sub}</span>
              </span>
            </button>
          ))}
        </div>
      ))}
    </div>
  )
}
