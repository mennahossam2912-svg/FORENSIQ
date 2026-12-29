import { useEffect, useState } from 'react'
import { Outlet } from 'react-router-dom'
import { PanelLeftClose, PanelLeftOpen } from 'lucide-react'
import { LogoOnDark } from './Logo'
import { SidebarNav } from './Sidebar'
import { TopBar } from './TopBar'
import { Drawer } from '../ui/Dialog'
import { cn } from '../../lib/cn'

const COLLAPSED_KEY = 'forensiq.sidebar-collapsed'

function readCollapsed(): boolean {
  try {
    return window.localStorage.getItem(COLLAPSED_KEY) === '1'
  } catch {
    return false
  }
}

export function AppShell() {
  const [collapsed, setCollapsed] = useState(readCollapsed)
  const [mobileOpen, setMobileOpen] = useState(false)

  useEffect(() => {
    try {
      window.localStorage.setItem(COLLAPSED_KEY, collapsed ? '1' : '0')
    } catch {
      // Non-critical preference.
    }
  }, [collapsed])

  useEffect(() => {
    const open = () => setMobileOpen(true)
    document.addEventListener('forensiq:open-nav', open)
    return () => document.removeEventListener('forensiq:open-nav', open)
  }, [])

  return (
    <div className="flex min-h-screen bg-base">
      <aside
        className={cn(
          'sticky top-0 hidden h-screen shrink-0 flex-col border-r border-line bg-sidebar transition-[width] lg:flex',
          collapsed ? 'w-16' : 'w-60',
        )}
      >
        <div
          className={cn(
            'flex h-14 items-center border-b border-white/10',
            collapsed ? 'justify-center px-2' : 'justify-between px-4',
          )}
        >
          <LogoOnDark compact={collapsed} />
          {collapsed ? null : (
            <button
              type="button"
              onClick={() => setCollapsed(true)}
              aria-label="Collapse sidebar"
              className="rounded p-1 text-sidebar-muted hover:bg-white/5 hover:text-sidebar-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            >
              <PanelLeftClose className="h-4 w-4" aria-hidden="true" />
            </button>
          )}
        </div>

        <SidebarNav collapsed={collapsed} />

        {collapsed ? (
          <div className="border-t border-white/10 p-2">
            <button
              type="button"
              onClick={() => setCollapsed(false)}
              aria-label="Expand sidebar"
              className="flex w-full items-center justify-center rounded p-2 text-sidebar-muted hover:bg-white/5 hover:text-sidebar-ink focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
            >
              <PanelLeftOpen className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>
        ) : null}
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <TopBar />
        <main className="mx-auto w-full max-w-[1440px] flex-1 px-4 py-6 sm:px-6 lg:px-8">
          <Outlet />
        </main>
      </div>

      <Drawer
        open={mobileOpen}
        onClose={() => setMobileOpen(false)}
        title="Navigation"
        description="ForensIQ memory forensics"
      >
        <div className="-mx-5 -my-4 flex h-full flex-col bg-sidebar">
          <div className="border-b border-white/10 px-4 py-3">
            <LogoOnDark />
          </div>
          <SidebarNav />
        </div>
      </Drawer>
    </div>
  )
}
