import type {
  AssistantConversationDetail,
  AssistantConversationItem,
  SendAssistantMessageResponse,
} from '../types/api'
import { apiRequest } from '../lib/http'

/** Case-scoped investigation assistant (rule-based context engine, persisted conversations). */
export const assistantApi = {
  listConversations: (caseId: number, signal?: AbortSignal) =>
    apiRequest<AssistantConversationItem[]>(`/cases/${caseId}/assistant/conversations`, { signal }),

  getConversation: (caseId: number, conversationId: number, signal?: AbortSignal) =>
    apiRequest<AssistantConversationDetail>(
      `/cases/${caseId}/assistant/conversations/${conversationId}`,
      { signal },
    ),

  sendMessage: (caseId: number, content: string, conversationId?: number) =>
    apiRequest<SendAssistantMessageResponse>(`/cases/${caseId}/assistant/messages`, {
      method: 'POST',
      body: { content, conversationId: conversationId ?? null },
    }),
}
