import type { UserProfile } from '../types/api'
import { apiRequest } from '../lib/http'

export const usersApi = {
  getMe: (signal?: AbortSignal) => apiRequest<UserProfile>('/users/me', { signal }),

  updateMe: (name: string) =>
    apiRequest<UserProfile>('/users/me', { method: 'PUT', body: { name } }),
}
