import type { ReactNode, ThHTMLAttributes, TdHTMLAttributes } from 'react'
import { cn } from '../../lib/cn'

export function Table({
  children,
  className,
  minWidth = 'min-w-[880px]',
  label,
}: {
  children: ReactNode
  className?: string
  minWidth?: string
  label?: string
}) {
  return (
    <div className="w-full overflow-x-auto">
      <table className={cn('data-table', minWidth, className)} aria-label={label}>
        {children}
      </table>
    </div>
  )
}

export function Th({
  children,
  className,
  ...rest
}: ThHTMLAttributes<HTMLTableCellElement>) {
  return (
    <th scope="col" className={className} {...rest}>
      {children}
    </th>
  )
}

export function Td({
  children,
  className,
  ...rest
}: TdHTMLAttributes<HTMLTableCellElement>) {
  return (
    <td className={className} {...rest}>
      {children}
    </td>
  )
}

export function TableStateRow({ colSpan, children }: { colSpan: number; children: ReactNode }) {
  return (
    <tr>
      <td colSpan={colSpan} className="border-b-0 px-3 py-0">
        {children}
      </td>
    </tr>
  )
}
