import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { MessageSquarePlus, Send, Sparkles } from 'lucide-react'
import { assistantApi } from '../api/assistant'
import { CaseSelect, useCaseOptions } from '../components/CaseSelect'
import { PageHeader } from '../components/layout/PageHeader'
import { Badge } from '../components/ui/Badge'
import { Button } from '../components/ui/Button'
import { Card, CardBody, CardHeader } from '../components/ui/Card'
import { Select, TextInput } from '../components/ui/Form'
import { EmptyState, ErrorState, Skeleton } from '../components/ui/Feedback'
import { formatDateTime } from '../lib/format'
import { cn } from '../lib/cn'
import type { AssistantMessageItem } from '../types/api'

const RULE_PROVIDER = 'forensiq-rules'

export function AiInvestigationPage() {
  const queryClient = useQueryClient()
  const cases = useCaseOptions()
  const caseItems = cases.data?.items ?? []
  const [caseId, setCaseId] = useState<number | undefined>(undefined)
  // 'new' means the next message creates a fresh conversation; undefined means "follow the list".
  const [selection, setSelection] = useState<number | 'new' | undefined>(undefined)
  const [draft, setDraft] = useState('')
  const listRef = useRef<HTMLDivElement>(null)
  const bottomRef = useRef<HTMLDivElement>(null)

  const effectiveCaseId = caseId ?? caseItems[0]?.id

  const conversations = useQuery({
    queryKey: ['assistant-conversations', effectiveCaseId],
    queryFn: ({ signal }) => assistantApi.listConversations(effectiveCaseId!, signal),
    enabled: effectiveCaseId !== undefined,
  })

  const items = conversations.data ?? []
  const effectiveConversationId =
    selection === 'new' ? undefined : (selection ?? items[0]?.conversationId)

  const detail = useQuery({
    queryKey: ['assistant-conversation', effectiveCaseId, effectiveConversationId],
    queryFn: ({ signal }) =>
      assistantApi.getConversation(effectiveCaseId!, effectiveConversationId!, signal),
    enabled: effectiveCaseId !== undefined && effectiveConversationId !== undefined,
  })

  const send = useMutation({
    mutationFn: (content: string) =>
      assistantApi.sendMessage(effectiveCaseId!, content, effectiveConversationId),
    onSuccess: (response) => {
      setDraft('')
      setSelection(response.conversationId)
      void queryClient.invalidateQueries({ queryKey: ['assistant-conversations', effectiveCaseId] })
      void queryClient.invalidateQueries({
        queryKey: ['assistant-conversation', effectiveCaseId, response.conversationId],
      })
    },
  })

  const messages = detail.data?.messages ?? []
  const provider = detail.data?.provider ?? items.find((c) => c.conversationId === effectiveConversationId)?.provider
  const isRuleBased = provider === RULE_PROVIDER || provider === undefined

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ block: 'end' })
  }, [messages.length, send.isPending])

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const text = draft.trim()
    if (!text || send.isPending || effectiveCaseId === undefined) return
    send.mutate(text)
  }

  function newChat() {
    setSelection('new')
    setDraft('')
  }

  return (
    <div>
      <PageHeader
        eyebrow="Assistant"
        title="AI Investigation"
        description="Ask questions about the selected case. Answers are grounded in its artifacts, findings, and timeline, and cite evidence references where available."
      />

      <Card>
        <CardHeader
          title="Investigation assistant"
          description="Conversations are saved per case and visible to case members."
          actions={
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone={isRuleBased ? 'medium' : 'accent'}>
                {isRuleBased ? 'Local rule-based assistant' : `${provider} · ${detail.data?.model ?? ''}`}
              </Badge>
              <Button size="sm" variant="ghost" icon={<MessageSquarePlus className="h-4 w-4" aria-hidden="true" />} onClick={newChat}>
                New chat
              </Button>
            </div>
          }
        />
        <div className="flex flex-wrap items-end gap-3 border-b border-line px-4 py-3">
          <CaseSelect
            value={effectiveCaseId}
            onChange={(next) => {
              setCaseId(next)
              setSelection(undefined)
            }}
          />
          <div className="flex min-w-56 flex-1 items-end gap-2">
            <label className="field-label mb-0" htmlFor="assistant-conversation">
              Conversation
            </label>
            <Select
              id="assistant-conversation"
              aria-label="Conversation"
              value={selection === 'new' ? 'new' : (effectiveConversationId?.toString() ?? '')}
              onChange={(event) =>
                setSelection(event.target.value === 'new' ? 'new' : Number(event.target.value))
              }
              className="h-10 w-full"
            >
              <option value="new">New conversation</option>
              {items.length === 0 ? <option value="" disabled>No saved conversations</option> : null}
              {items.map((conversation) => (
                <option key={conversation.conversationId} value={conversation.conversationId}>
                  {conversation.title} · {conversation.messageCount} msgs
                </option>
              ))}
            </Select>
          </div>
        </div>

        <CardBody className="flex h-[30rem] flex-col p-0">
          {cases.isLoading || conversations.isLoading ? (
            <div className="space-y-3 p-4">
              {Array.from({ length: 4 }).map((_, index) => (
                <Skeleton key={index} className="h-14 w-full" />
              ))}
            </div>
          ) : conversations.isError ? (
            <ErrorState
              title="Could not load conversations"
              message={conversations.error instanceof Error ? conversations.error.message : 'Try again.'}
              onRetry={() => void conversations.refetch()}
            />
          ) : effectiveCaseId === undefined ? (
            <EmptyState
              title="No cases in scope"
              description="Start an analysis on a case, then ask the assistant about its results."
              icon={<Sparkles className="h-6 w-6" />}
            />
          ) : effectiveConversationId === undefined || messages.length === 0 ? (
            <div className="flex flex-1 flex-col items-center justify-center gap-3 p-8 text-center">
              <Sparkles className="h-7 w-7 text-muted" aria-hidden="true" />
              <div>
                <p className="text-sm font-semibold text-ink">Ask about this case</p>
                <p className="mx-auto mt-1 max-w-md text-xs leading-relaxed text-muted">
                  Try “summarize the suspicious processes”, “what findings need review?”, or
                  “what happened on the timeline?”. Answers cite artifact and finding IDs from the
                  selected case only.
                </p>
              </div>
            </div>
          ) : detail.isError ? (
            <ErrorState
              title="Could not load conversation"
              message={detail.error instanceof Error ? detail.error.message : 'Try again.'}
              onRetry={() => void detail.refetch()}
            />
          ) : detail.isLoading ? (
            <div className="space-y-3 p-4">
              {Array.from({ length: 4 }).map((_, index) => (
                <Skeleton key={index} className="h-14 w-full" />
              ))}
            </div>
          ) : (
            <div ref={listRef} className="flex-1 space-y-4 overflow-y-auto p-4" aria-live="polite">
              {messages.map((message) => (
                <MessageBubble key={message.messageId} message={message} />
              ))}
              {send.isPending ? (
                <div className="flex justify-start">
                  <div className="rounded-md border border-line bg-surface-2 px-3.5 py-2.5 text-sm text-muted">
                    Thinking…
                  </div>
                </div>
              ) : null}
              <div ref={bottomRef} />
            </div>
          )}

          <form onSubmit={submit} className="flex items-center gap-2 border-t border-line p-3">
            <label className="relative flex-1">
              <span className="sr-only">Ask the investigation assistant</span>
              <Sparkles className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted" aria-hidden="true" />
              <TextInput
                value={draft}
                onChange={(event) => setDraft(event.target.value)}
                placeholder="Ask about processes, findings, timeline…"
                className="pl-9"
                maxLength={2000}
                disabled={effectiveCaseId === undefined}
              />
            </label>
            <Button
              type="submit"
              variant="primary"
              disabled={!draft.trim() || send.isPending || effectiveCaseId === undefined}
              loading={send.isPending}
              icon={<Send className="h-4 w-4" aria-hidden="true" />}
            >
              Ask
            </Button>
          </form>
          {send.isError ? (
            <p className="border-t border-line px-3 py-2 text-xs text-status-critical">
              {send.error instanceof Error ? send.error.message : 'The assistant could not answer. Try again.'}
            </p>
          ) : null}
        </CardBody>
      </Card>

      <div className="mt-4 grid gap-3 sm:grid-cols-3">
        <RuleCard title="Grounded in case data" body="Answers are built from the selected case's artifacts, findings, runs, and timeline — never from other cases." />
        <RuleCard title="Cited provenance" body="Responses reference finding IDs and artifact stable IDs so claims can be traced back to evidence." />
        <RuleCard title="Advisory only" body="Assistant output is interpretation. It never confirms or dismisses a finding — that stays with the investigator." />
      </div>
    </div>
  )
}

function MessageBubble({ message }: { message: AssistantMessageItem }) {
  const isUser = message.role === 'user'
  return (
    <div className={cn('flex', isUser ? 'justify-end' : 'justify-start')}>
      <div
        className={cn(
          'max-w-[85%] rounded-md border px-3.5 py-2.5 text-sm',
          isUser ? 'border-accent/50 bg-accent/10 text-ink' : 'border-line bg-surface-2 text-ink',
        )}
      >
        <p className="mb-1 flex items-center gap-2 text-[10px] font-semibold uppercase tracking-wide text-muted">
          {isUser ? 'You' : 'ForensIQ assistant'}
          {!isUser ? '· advisory' : ''}
          <span className="font-normal normal-case">{formatDateTime(message.createdAtUtc)}</span>
        </p>
        <p className="whitespace-pre-wrap leading-relaxed">{message.content}</p>
        {!isUser && message.evidenceReferences.length > 0 ? (
          <div className="mt-2 flex flex-wrap gap-1">
            {message.evidenceReferences.map((ref) => (
              <Badge key={ref} tone="outline" >
                <span className="font-mono text-[9px]">{ref}</span>
              </Badge>
            ))}
          </div>
        ) : null}
      </div>
    </div>
  )
}

function RuleCard({ title, body }: { title: string; body: string }) {
  return (
    <div className="surface-panel p-4">
      <p className="text-xs font-semibold text-ink">{title}</p>
      <p className="mt-1 text-[11px] leading-relaxed text-muted">{body}</p>
    </div>
  )
}
