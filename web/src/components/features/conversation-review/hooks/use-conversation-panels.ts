import { useCallback, useState } from 'react'

import { useMinWidth } from '@/hooks/use-breakpoint'

/** Every side panel, in the order their tabs read. */
const SIDE_PANELS = ['grade', 'ai', 'feedback', 'reference', 'notes', 'config'] as const

/**
 * A part that can stand beside a conversation rather than in place of it: the grade, what the AI suggests for it,
 * the graders' conversation with the student about the grade, the solution it is judged against, what has been
 * written about it, or the settings the examiner ran on.
 */
export type SidePanelId = (typeof SIDE_PANELS)[number]

/**
 * One of the parts a conversation is read in. The conversation itself is never beside anything, since it is what
 * the others are read against.
 */
export type ConversationPanelId = 'conversation' | SidePanelId

/**
 * What {@link useConversationPanels} hands back.
 */
export type UseConversationPanelsResult = {
  /** The part picked last, the grade standing in for AI suggestions that aren't there. */
  selectedTabId: ConversationPanelId
  /** Which of the side panels is showing, which is never the conversation or a panel with a column of its own. */
  sideTabId: SidePanelId
  /** The side panels that are tabs, in the order they read. */
  sideTabIds: SidePanelId[]
  /** Shows another part. */
  selectTab: (tabId: ConversationPanelId) => void
  /** Whether there is room to stand the transcript and the side panels next to each other. */
  isSplit: boolean
  /** Whether there is room for the reference to stop being a tab and simply stay on screen. */
  hasReferenceColumn: boolean
  /** Puts the reader back on the conversation. */
  reset: () => void
}

/**
 * A grade there is to give beside the conversation.
 */
type GradeToGive = {
  /** Whether the AI suggests something for it. */
  hasProposal: boolean
}

/**
 * What {@link useConversationPanels} is told about the conversation.
 */
type UseConversationPanelsOptions = {
  /** The grade there is to give on the problem; null where there is none. */
  gradeToGive: GradeToGive | null
  /** The note the reader was sent to; null when they came in for the conversation itself. */
  landingNoteId: string | null
  /** The part the dialog's first opening starts on; null for the conversation. */
  initialTabId: SidePanelId | null
}

/**
 * Decides how much of a conversation stands on screen at once, and which part the reader is looking at.
 *
 * Which part stands beside the conversation is not simply the part the reader picked, since what the viewport
 * can give changes which parts are tabs at all: a reader who picked the reference on a narrow screen is looking
 * straight at it on a wide one, so the side falls to the first tab left. The grade stands first wherever there is
 * one, and a pick of any part that goes with a grade falls the same way where there isn't one. A pick of the AI's
 * suggestions reads as the grade where it suggested nothing, and comes back once it did.
 *
 * The pick is held for as long as the dialog stays up, so stepping to the next item stays on the part being read.
 * Being sent to a note turns to the notes. Every later opening starts on the conversation.
 *
 * @param options - What the panels depend on.
 *
 * @returns The layout as described by {@link UseConversationPanelsResult}.
 */
export function useConversationPanels({
  gradeToGive,
  landingNoteId,
  initialTabId,
}: UseConversationPanelsOptions): UseConversationPanelsResult {
  // The part the reader picked, starting where the first opening was sent
  const [selectedTabId, setSelectedTabId] = useState<ConversationPanelId>(
    initialTabId ?? 'conversation'
  )

  // Which note the reader has already been taken to, so that being sent to one is what moves them rather
  // than its still being named after they have walked off it
  const [shownNoteId, setShownNoteId] = useState(landingNoteId)

  // A note the reader has not been taken to yet
  if (shownNoteId !== landingNoteId) {
    // Taken to as of now
    setShownNoteId(landingNoteId)

    // Onto the notes, unless the reader was sent nowhere
    if (landingNoteId !== null) setSelectedTabId('notes')
  }

  // The dialog runs to 72rem, so the split only earns its place once the viewport can actually give it that
  const isSplit = useMinWidth('xl')

  // Whether the reference can stay on screen, so judging the conversation doesn't hide the very thing the
  // judgement is made from
  const hasReferenceColumn = useMinWidth('2xl')

  // Which of the panels have something to show as a tab, the reference having none once it has a column
  const isTab: Record<SidePanelId, boolean> = {
    grade: gradeToGive !== null,
    ai: gradeToGive?.hasProposal === true,
    feedback: gradeToGive !== null,
    reference: !hasReferenceColumn,
    notes: true,
    config: true,
  }

  // The side panels that are tabs, in order
  const sideTabIds = SIDE_PANELS.filter((id) => isTab[id])

  // The part picked, a pick of the AI's suggestions reading as the grade where there are none
  const shownTabId = selectedTabId === 'ai' && !isTab.ai ? 'grade' : selectedTabId

  // The side panel showing: the one picked while it is still a tab, and the first tab otherwise
  const sideTabId = sideTabIds.find((id) => id === shownTabId) ?? sideTabIds[0]

  // A function which puts the reader back on the conversation
  const reset = useCallback(() => setSelectedTabId('conversation'), [setSelectedTabId])

  // What stands on screen, and the way to show something else
  return {
    selectedTabId: shownTabId,
    sideTabId,
    sideTabIds,
    selectTab: setSelectedTabId,
    isSplit,
    hasReferenceColumn,
    reset,
  }
}
