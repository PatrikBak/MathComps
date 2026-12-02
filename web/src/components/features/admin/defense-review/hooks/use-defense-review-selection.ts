import { useCallback, useMemo } from 'react'

import { useSteppedSelection, type UseSteppedSelectionResult } from '@/hooks/use-stepped-selection'
import { stepTarget } from '@/lib/stepping'

/** The key that skips to the next conversation still unread, as printed on the keyboard. */
export const NEXT_UNREAD_KEY = 'u'

/**
 * What {@link useDefenseReviewSelection} hands back: the walk through the queue, plus a skip over what has
 * already been read.
 */
export type UseDefenseReviewSelectionResult = UseSteppedSelectionResult & {
  /** Moves to the next conversation along that is still unread, staying put when none is. */
  stepUnread: () => void
  /** Whether an unread conversation sits further along the queue. */
  canStepUnread: boolean
}

/**
 * What {@link useDefenseReviewSelection} walks.
 */
type UseDefenseReviewSelectionOptions = {
  /** Every loaded conversation's id, in the order the queue shows them. */
  orderedConversationIds: string[]
  /** Which of those are still unread, as of the last time the queue was read. */
  unreadConversationIds: ReadonlySet<string>
  /** The conversation the address named when the queue opened; null when it named none. */
  initialOpenId: string | null
}

/**
 * Holds which conversation is being read and walks the queue from it, with a skip past whatever has already been
 * read.
 *
 * @param options - The queue's conversations, which of them are unread, and the one open at first.
 *
 * @returns The selection as described by {@link UseDefenseReviewSelectionResult}.
 */
export function useDefenseReviewSelection({
  orderedConversationIds,
  unreadConversationIds,
  initialOpenId,
}: UseDefenseReviewSelectionOptions): UseDefenseReviewSelectionResult {
  // The walk through the queue
  const selection = useSteppedSelection({ orderedIds: orderedConversationIds, initialOpenId })

  // The pieces of the walk the skip reads
  const { openId, open } = selection

  // Where the next unread conversation is, only ever forward, since a backlog is worked from where the reader is
  // towards the end
  const nextUnreadId = useMemo(
    () => stepTarget(orderedConversationIds, openId, 1, (id) => !unreadConversationIds.has(id)),
    [orderedConversationIds, openId, unreadConversationIds]
  )

  // Skips whatever has already been read
  const stepUnread = useCallback(() => {
    // Skip there, unless the rest of the queue has been read
    if (nextUnreadId !== null) open(nextUnreadId)
  }, [nextUnreadId, open])

  // Whether there is an unread one to skip to
  const canStepUnread = nextUnreadId !== null

  // The walk, and the skip on top of it
  return { ...selection, stepUnread, canStepUnread }
}
