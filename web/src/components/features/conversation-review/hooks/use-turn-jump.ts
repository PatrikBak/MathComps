import { flushSync } from 'react-dom'

import { focusForReader } from '@/components/shared/utils/focus-utils'
import { useKeyedState } from '@/hooks/use-keyed-state'

import type { LinkedTurn } from '../model/conversation-detail'
import type { UseConversationPanelsResult } from './use-conversation-panels'

/**
 * What {@link useTurnJump} works with.
 */
type UseTurnJumpOptions = {
  /** Which item of the page's list is open; null while none is. */
  openId: string | null
  /** How much stands on screen at once, and which part the reader is looking at. */
  panels: UseConversationPanelsResult
  /** Shows another of the author's conversations about the problem. */
  showConversation: (conversationId: string) => void
}

/**
 * What {@link useTurnJump} hands back.
 */
type UseTurnJumpResult = {
  /** The turn last jumped to; null while none was. */
  jumpedTo: LinkedTurn | null
  /** Shows a linked turn, in whichever of the author's conversations holds it. */
  jumpTo: (turn: LinkedTurn) => void
  /** Shows a conversation the reader picked themself, leaving the jump behind. */
  switchConversation: (conversationId: string) => void
}

/**
 * Jumping to a turn something beside the conversation links to.
 *
 * The turn can sit in a conversation other than the one on screen, and where every part is a tab the transcript
 * is hidden behind the one holding the link. The jump is forgotten once the reader steps to another item, picks
 * a conversation themself or turns to the notes.
 *
 * @param options - The open item and the way to show its parts.
 *
 * @returns The turn jumped to and the ways of moving, as described by {@link UseTurnJumpResult}.
 */
export function useTurnJump({
  openId,
  panels,
  showConversation,
}: UseTurnJumpOptions): UseTurnJumpResult {
  // The turn last jumped to
  const [jumpedTo, setJumpedTo] = useKeyedState<LinkedTurn | null>(openId, null)

  // Under the notes a ring names the reply a note is about, so turning to them ends the jump
  if (panels.sideTabId === 'notes' && jumpedTo !== null) setJumpedTo(null)

  // A function which shows a linked turn
  const jumpTo = (turn: LinkedTurn) => {
    // The dialog the link was pressed in, read while the link still holds the focus
    const dialog = document.activeElement?.closest('[role="dialog"]') ?? null

    // Committed at once, before the turn is named again below
    flushSync(() => {
      // Nothing jumped to for a moment, so the same link pressed again moves there again
      setJumpedTo(null)

      // The transcript on screen where it is a tab of its own, since a hidden one has nothing to scroll
      if (!panels.isSplit) panels.selectTab('conversation')
    })

    // The transcript's tab takes the focus, the link now being hidden along with what held it
    if (!panels.isSplit) {
      focusForReader(
        dialog?.querySelector<HTMLElement>('[role="tab"][aria-selected="true"]') ?? null
      )
    }

    // The conversation holding the turn, which may be the one on screen already
    showConversation(turn.conversationId)

    // The turn to move to
    setJumpedTo(turn)
  }

  // A function which shows a conversation the reader picked
  const switchConversation = (conversationId: string) => {
    // The jump left behind, so coming back to its conversation doesn't move there again
    setJumpedTo(null)

    // The one picked
    showConversation(conversationId)
  }

  // The turn jumped to, and the ways of moving
  return { jumpedTo, jumpTo, switchConversation }
}
