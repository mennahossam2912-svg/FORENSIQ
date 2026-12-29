/* oxlint-disable react/only-export-components */
import { useQuery } from '@tanstack/react-query'
import { casesApi } from '../api/cases'
import { Select } from './ui/Form'
import { Skeleton } from './ui/Feedback'

/**
 * Shared "choose a case you can access" control used by the analysis, findings,
 * timeline and activity pages. Options come from the real role-scoped case list.
 */
export function useCaseOptions() {
  return useQuery({
    queryKey: ['case-options'],
    queryFn: ({ signal }) => casesApi.list({ pageSize: 100, sort: 'updated', direction: 'desc' }, signal),
  })
}

export function CaseSelect({
  value,
  onChange,
  id = 'case-select',
  label = 'Case',
}: {
  value: number | undefined
  onChange: (caseId: number | undefined) => void
  id?: string
  label?: string
}) {
  const cases = useCaseOptions()
  const items = cases.data?.items ?? []

  return (
    <div className="flex items-end gap-2">
      <label className="field-label mb-0" htmlFor={id}>
        {label}
      </label>
      {cases.isLoading ? (
        <Skeleton className="h-10 w-64" />
      ) : (
        <Select
          id={id}
          aria-label={label}
          value={value?.toString() ?? ''}
          onChange={(event) => onChange(event.target.value ? Number(event.target.value) : undefined)}
          className="h-10 w-72 max-w-full"
        >
          {items.length === 0 ? <option value="">No cases in scope</option> : null}
          {items.map((item) => (
            <option key={item.id} value={item.id}>
              {item.caseNumber} · {item.title}
            </option>
          ))}
        </Select>
      )}
    </div>
  )
}
