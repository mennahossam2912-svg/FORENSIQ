import type { PagedResult, WorkspaceMember, WorkspaceSummary } from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

export const workspacesApi = {
  list: (pageSize = 100) =>
    apiRequest<PagedResult<WorkspaceSummary>>(`/workspaces${toQuery({ pageSize })}`),

  members: (workspaceId: number, pageSize = 100) =>
    apiRequest<PagedResult<WorkspaceMember>>(
      `/workspaces/${workspaceId}/members${toQuery({ pageSize })}`,
    ),
}
