import { apiRequest, toQuery } from '../lib/http'
import type { NotificationItem, PagedResult, UnreadCount } from '../types/api'

export interface NotificationListParams {
  unreadOnly?: boolean
  page?: number
  pageSize?: number
}

export const notificationsApi = {
  list: (params: NotificationListParams = {}, signal?: AbortSignal) =>
    apiRequest<PagedResult<NotificationItem>>(`/notifications${toQuery({ ...params })}`, { signal }),

  unreadCount: (signal?: AbortSignal) =>
    apiRequest<UnreadCount>('/notifications/unread-count', { signal }),

  markRead: (notificationId: number) =>
    apiRequest<NotificationItem>(`/notifications/${notificationId}/read`, { method: 'POST' }),

  markAllRead: () => apiRequest<UnreadCount>('/notifications/read-all', { method: 'POST' }),
}
