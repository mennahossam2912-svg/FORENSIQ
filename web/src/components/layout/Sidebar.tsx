/* oxlint-disable react/only-export-components */
import { NavLink } from 'react-router-dom'
import {
  Bell,
  Clock,
  FileText,
  FolderKanban,
  GitBranch,
  HardDrive,
  History,
  LayoutDashboard,
  ListChecks,
  Microscope,
  Settings,
  Share2,
  Sparkles,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'
import { Tooltip } from '../ui/Tooltip'

interface NavItem {
  label: string
  to?: string
  icon: LucideIcon
  /** Backend not implemented (or the screen is deferred) â€” rendered as a non-link. */
  disabled?: boolean
  hint?: string
}

export const sidebarItems: NavItem[] = [
  { label: 'Dashboard', to: '/dashboard', icon: LayoutDashboard },
  { label: 'Cases', to: '/cases', icon: FolderKanban },
  { label: 'Evidence', to: '/evidence', icon: HardDrive },
  { label: 'Investigations', to: '/investigations', icon: Microscope },
  { label: 'Findings', to: '/findings', icon: ListChecks },
  { label: 'Reports', to: '/reports', icon: FileText },
  { label: 'Process Tree', to: '/process-tree', icon: GitBranch },
  { label: 'Correlation Graph', to: '/correlation', icon: Share2 },
  { label: 'Incident Timeline', to: '/timeline', icon: Clock },
  { label: 'AI Investigation', to: '/ai-investigation', icon: Sparkles },
  { label: 'Activity History', to: '/activity', icon: History },
  { label: 'Notifications', to: '/notifications', icon: Bell },
  { label: 'Settings', to: '/settings', icon: Settings },
]

function NavEntry({ item, collapsed }: { item: NavItem; collapsed: boolean }) {
  const Icon = item.icon

  const body = (
    <span
      className={cn(
        'relative flex items-center gap-3 rounded px-2.5 py-2 text-sm font-medium transition-colors',
        collapsed && 'justify-center px-0',
        item.disabled
          ? 'cursor-not-allowed text-sidebar-muted/55'
          : 'text-sidebar-muted hover:bg-white/5 hover:text-sidebar-ink',
      )}
    >
      <Icon className="h-4 w-4 shrink-0" aria-hidden="true" />
      {collapsed ? <span className="sr-only">{item.label}</span> : <span>{item.label}</span>}
      {item.disabled && !collapsed ? (
        <span className="ml-auto text-[9px] uppercase tracking-wide text-sidebar-muted/60">soon</span>
      ) : null}
    </span>
  )

  if (item.disabled || !item.to) {
    return (
      <li>
        <WithOptionalTooltip label={item.hint ?? 'Not available yet'} enabled={collapsed}>
          <span
            aria-disabled="true"
            title={item.hint ?? 'Not available yet'}
            className="block w-full"
            data-disabled="true"
          >
            {body}
          </span>
        </WithOptionalTooltip>
      </li>
    )
  }

  return (
    <li>
      <WithOptionalTooltip label={item.label} enabled={collapsed}>
        <NavLink
          to={item.to}
          aria-label={item.label}
          className={({ isActive }) =>
            cn(
              'relative flex items-center gap-3 rounded px-2.5 py-2 text-sm font-medium transition-colors',
              collapsed && 'justify-center px-0',
              isActive
                ? 'bg-accent/15 text-sidebar-ink before:absolute before:left-0 before:top-1.5 before:bottom-1.5 before:w-0.5 before:rounded-full before:bg-accent'
                : 'text-sidebar-muted hover:bg-white/5 hover:text-sidebar-ink',
            )
          }
        >
          <Icon className="h-4 w-4 shrink-0" aria-hidden="true" />
          {collapsed ? <span className="sr-only">{item.label}</span> : <span>{item.label}</span>}
        </NavLink>
      </WithOptionalTooltip>
    </li>
  )
}

function WithOptionalTooltip({
  label,
  enabled,
  children,
}: {
  label: string
  enabled: boolean
  children: ReactNode
}) {
  if (!enabled) {
    return <>{children}</>
  }
  return <Tooltip label={label}>{children}</Tooltip>
}

export function SidebarNav({ collapsed = false }: { collapsed?: boolean }) {
  return (
    <nav aria-label="Main navigation" className="flex-1 overflow-y-auto px-2 py-3">
      <ul className="space-y-0.5">
        {sidebarItems.map((item) => (
          <NavEntry key={item.label} item={item} collapsed={collapsed} />
        ))}
      </ul>
    </nav>
  )
}

