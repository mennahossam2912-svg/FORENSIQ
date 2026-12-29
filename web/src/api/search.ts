import type { SearchResults } from '../types/api'
import { apiRequest, toQuery } from '../lib/http'

export const searchApi = {
  search: (q: string, limit = 5, signal?: AbortSignal) =>
    apiRequest<SearchResults>(`/search${toQuery({ q, limit })}`, { signal }),
}
