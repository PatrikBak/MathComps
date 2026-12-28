import { useFocusReturn } from '@/hooks/use-focus-return'
import { useKeyedState } from '@/hooks/use-keyed-state'
import type { QueryUiState } from '@/lib/query-ui-state'

import type {
  AuthorConversation,
  AuthorConversationsResult,
  ConversationDetail,
  CountingWindow,
} from '../model/conversation-detail'
import type { ConversationListSync } from '../model/conversation-list-sync'
import { useConversationDetail } from './use-conversation-detail'
import {
  type SidePanelId,
  useConversationPanels,
  type UseConversationPanelsResult,
} from './use-conversation-panels'
import {
  useConversationReadMarking,
  type UseConversationReadMarkingResult,
} from './use-conversation-read-marking'
import { useConversationReadState } from './use-conversation-read-state'

/**
 * What {@link useConversationDialog} hands back.
 */
export type UseConversationDialogResult = {
  /**
   * The conversation on screen, as it arrived; null until it has. A switch to another of the author's
   * conversations leaves it up until that one arrives.
   */
  detail: ConversationDetail | null
  /** Every conversation the author held about the problem, oldest first; null until they have arrived. */
  conversations: AuthorConversation[] | null
  /** How far reading what goes on screen has got. */
  uiState: QueryUiState
  /** How much stands on screen at once, and which part the reader is looking at. */
  panels: UseConversationPanelsResult
  /** Whether the conversation counts as read, and where the last pass through it stopped. */
  readMarking: UseConversationReadMarkingResult
  /** Which reply a new note will stand against; null for the conversation as a whole. */
  noteTurnId: string | null
  /** Points a new note at another reply, or at the conversation as a whole. */
  setNoteTurnId: (turnId: string | null) => void
  /** Shows another of the author's conversations about the problem. */
  selectConversation: (conversationId: string) => void
  /** Wipes the dialog session once the dialog has finished leaving, and hands focus back to the page. */
  handleClosed: () => void
}

/**
 * A grade on the problem, as far as the dialog's own state depends on it.
 */
type DialogGrading = {
  /** Which of the conversations the grade is read from, and up to when. */
  window: CountingWindow
  /** Whether the AI suggests something for the grade. */
  hasProposal: boolean
}

/**
 * What {@link useConversationDialog} is told about the dialog.
 */
type UseConversationDialogOptions = {
  /** Which item of the page's list is open; null while none is. */
  openId: string | null
  /** Every conversation the author held about the open item's problem, as far as reading them has got. */
  conversationList: AuthorConversationsResult
  /**
   * Whether each item is itself one of an author's conversations, which the dialog then starts on rather than
   * on the first they held.
   */
  itemsAreConversations: boolean
  /** The grade on the problem; null where nobody grades the author. */
  grading: DialogGrading | null
  /** The lists the page holds conversations and their notes in. */
  listSync: ConversationListSync
  /** The note the reader was sent to; null when they came in for the conversation itself. */
  landingNoteId: string | null
  /** The part the dialog's first opening starts on; null for the conversation. */
  initialTabId: SidePanelId | null
  /** Runs once the dialog has finished leaving, after focus has gone back to the page. */
  onClosed: (() => void) | undefined
}

/**
 * Everything the conversation dialog reads and does: which of the author's conversations is on screen, reading
 * it, and closing.
 *
 * @param options - The open item and what the page holds about it.
 * @returns The dialog's state as described by {@link UseConversationDialogResult}.
 */
export function useConversationDialog({
  openId,
  conversationList,
  itemsAreConversations,
  grading,
  listSync,
  landingNoteId,
  initialTabId,
  onClosed,
}: UseConversationDialogOptions): UseConversationDialogResult {
  // Every conversation the author held about the problem, and how far reading them has got
  const { conversations, uiState: listUiState } = conversationList

  // The conversation the reader switched to, back on the one the item starts on whenever another opens
  const [pickedConversationId, selectConversation] = useKeyedState(
    openId,
    itemsAreConversations ? openId : null
  )

  // The conversation asked for: the one picked, else the author's first; null while neither is known
  const conversationId = pickedConversationId ?? conversations?.[0]?.id ?? null

  // The conversation asked for, read in full
  const { detail: arrived, uiState: detailUiState } = useConversationDetail(conversationId)

  // The last of the item's conversations to have arrived
  const [lastArrived, setLastArrived] = useKeyedState(openId, arrived)

  // A newer arrival, held from now on
  if (arrived !== null && arrived !== lastArrived) setLastArrived(arrived)

  // The conversation on screen: the one asked for, else the last one while a switch is on its way, so the
  // switch the reader pressed stays under their finger. Dropped once the one asked for fails, so that shows.
  const detail = arrived ?? (detailUiState.kind === 'failed' ? null : lastArrived)

  // The grade there is to give: the author is graded, and something they said counts toward it
  const gradeToGive =
    grading !== null && grading.window.countingConversationIds.length > 0 ? grading : null

  // How much of the conversation stands on screen at once, and which part the reader is looking at
  const panels = useConversationPanels({
    gradeToGive,
    landingNoteId,
    initialTabId,
  })

  // Recording which conversations have been read
  const { markRead, markUnread, markUnreadFrom } = useConversationReadState(listSync)

  // Whether the conversation asked for counts as read, and where the last pass through it stopped
  const readMarking = useConversationReadMarking(
    arrived,
    conversationId,
    markRead,
    markUnread,
    markUnreadFrom
  )

  // Which reply a new note will stand against, held here because the transcript marks it too
  const [noteTurnId, setNoteTurnId] = useKeyedState<string | null>(conversationId, null)

  // How far reading what goes on screen has got: a failed conversation, else the list until it has arrived,
  // since the list is what names the conversation
  const uiState =
    detailUiState.kind === 'failed' || listUiState.kind === 'ready' ? detailUiState : listUiState

  // A function which puts focus back on whatever stands for the item the reader ended on
  const returnFocus = useFocusReturn(openId)

  // A function which wipes the dialog session once the dialog has finished leaving
  const handleClosed = () => {
    // Back on the conversation for the next open
    panels.reset()

    // Forget every conversation this dialog session went through
    readMarking.reset()

    // Back on whatever stands for the item the reader ended on
    returnFocus()

    // Report the dialog as gone
    onClosed?.()
  }

  // What the dialog shows, and every way of acting on it
  return {
    detail,
    conversations,
    uiState,
    panels,
    readMarking,
    noteTurnId,
    setNoteTurnId,
    selectConversation,
    handleClosed,
  }
}
