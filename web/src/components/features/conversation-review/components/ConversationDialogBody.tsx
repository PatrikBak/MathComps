'use client'

import { useFormatter, useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import type { NamedDefenseTarget } from '@/components/features/defense/model/defense-types'
import { Button } from '@/components/shared/components/Button'
import type { ImageContext } from '@/components/shared/utils/media-utils'

import type { SidePanelId, UseConversationPanelsResult } from '../hooks/use-conversation-panels'
import { useNoteOnReply } from '../hooks/use-note-on-reply'
import type {
  AuthorConversation,
  ConversationDetail,
  CountingWindow,
  LinkedTurn,
} from '../model/conversation-detail'
import type { ConversationListSync } from '../model/conversation-list-sync'
import { ConversationPanes } from './ConversationPanes'
import { ExaminerConfigPanel } from './ExaminerConfigPanel'
import { NotesPanel } from './NotesPanel'
import { ReferencePane } from './ReferencePane'
import { TranscriptPane } from './TranscriptPane'
import { TurnJumpLink } from './TurnJumpLink'

/**
 * Where the images of a conversation's statement and reference are kept, by what it was held against.
 */
const IMAGE_CONTEXTS = {
  handout: 'handouts',
  problem: 'problems',
  archive: 'problems',
  proposal: 'problems',
} as const satisfies Record<NamedDefenseTarget['kind'], ImageContext>

/**
 * Which side panels a note is written in.
 */
const WRITES_NOTES = {
  grade: false,
  ai: false,
  feedback: false,
  reference: false,
  notes: true,
  config: false,
} as const satisfies Record<SidePanelId, boolean>

/**
 * Draws the link which jumps to one turn of the author's conversations.
 */
export type RenderTurnLink = (turn: LinkedTurn) => ReactNode

/**
 * A grade on the problem an author's conversations are about: which of them it is read from, and the parts it is
 * given and talked over in.
 */
export type ConversationGrading = {
  /** Which of the conversations the grade is read from, and up to when. */
  window: CountingWindow
  /** Where the grade is given. */
  gradePanel: ReactNode
  /** What the AI suggests for the grade, handed the way to link a turn; null where it suggests nothing. */
  aiPanel: ((renderTurnLink: RenderTurnLink) => ReactNode) | null
  /** The graders' conversation with the author about the grade. */
  feedbackPanel: ReactNode
}

/**
 * Props for the {@link ConversationDialogBody} component.
 */
type ConversationDialogBodyProps = {
  /** The conversation on screen, as it arrived. */
  detail: ConversationDetail
  /** The name the conversation's author goes by. */
  authorName: string
  /** Every conversation the author held about the problem, oldest first. */
  conversations: AuthorConversation[]
  /** The grade on the problem; null where nobody grades the author on it. */
  grading: ConversationGrading | null
  /** The lists the page holds conversations and their notes in. */
  listSync: ConversationListSync
  /** How much stands on screen at once, and which part the reader is looking at. */
  panels: UseConversationPanelsResult
  /** The first turn left to read since the reader's last pass; null while nothing marks one. */
  firstNewTurnId: string | null
  /** Picks the conversation up again from one of its turns. */
  onMarkUnreadFrom: (turnId: string) => void
  /** Which reply a new note will stand against; null for the conversation as a whole. */
  noteTurnId: string | null
  /** Points a new note at another reply, or at the conversation as a whole. */
  onNoteTurnIdChange: (turnId: string | null) => void
  /** The note the reader was sent to; null when they came in for the conversation itself. */
  landingNoteId: string | null
  /** Shows another of the author's conversations about the problem. */
  onSelectConversation: (conversationId: string) => void
  /** The turn last jumped to; null while none was. */
  jumpedTo: LinkedTurn | null
  /** Shows a linked turn, in whichever of the conversations holds it. */
  onJumpToTurn: (turn: LinkedTurn) => void
}

/**
 * One conversation as it is read: the exchange itself with the author's other conversations about the problem a
 * switch away, the grade, what the AI suggests for it and the graders' conversation with the author about it
 * where there is one to give, the solution it is judged against, what has been written about it, and what the
 * examiner was running on.
 *
 * Where the author is graded, a conversation started outside their entry's window is marked as not counting
 * toward the grade, and one the author kept talking in after the entry ended marks where it did.
 */
export function ConversationDialogBody({
  detail,
  authorName,
  conversations,
  grading,
  listSync,
  panels,
  firstNewTurnId,
  onMarkUnreadFrom,
  noteTurnId,
  onNoteTurnIdChange,
  landingNoteId,
  onSelectConversation,
  jumpedTo,
  onJumpToTurn,
}: ConversationDialogBodyProps) {
  // Shared conversation-dialog copy
  const t = useTranslations('conversationReview')

  // Dates in the reader's language
  const format = useFormatter()

  // Starting a note from the reply it is about
  const { composerRef, startNoteOn } = useNoteOnReply(panels.selectTab, onNoteTurnIdChange)

  // Which conversations the grade is read from, and up to when; null where nobody grades the author
  const countingWindow = grading?.window ?? null

  // A function which says whether a conversation counts toward the grade, which every one does where the author
  // isn't graded
  const counts = (conversationId: string) =>
    countingWindow === null || countingWindow.countingConversationIds.includes(conversationId)

  // Whether the switch says anything: there is another conversation to switch to, or one of them doesn't count
  const showsSwitch =
    conversations.length > 1 || conversations.some((conversation) => !counts(conversation.id))

  // The switch between the conversations, each by its number and when it started
  const conversationSwitch = showsSwitch && (
    <div className="flex shrink-0 flex-wrap gap-1.5 border-b border-hairline px-4 py-2">
      {conversations.map((conversation, index) => {
        // Whether this conversation is the one on screen
        const isShown = conversation.id === detail.id

        return (
          <Button
            key={conversation.id}
            size="sm"
            variant={isShown ? 'subtle' : 'ghost'}
            aria-pressed={isShown}
            onClick={() => onSelectConversation(conversation.id)}
          >
            {/* The conversation's number */}
            {t('conversationNumber', { number: index + 1 })}

            {/* When the conversation started */}
            <span className="text-xs text-muted">
              {format.dateTime(new Date(conversation.createdAt), {
                day: 'numeric',
                month: 'numeric',
                hour: '2-digit',
                minute: '2-digit',
              })}
            </span>

            {/* Outside the window the grade is read from */}
            {!counts(conversation.id) && (
              <span className="text-xs font-medium text-warning-light">{t('notCounting')}</span>
            )}
          </Button>
        )
      })}
    </div>
  )

  // A function which draws the link to one turn, naming its conversation where the author held several
  const renderTurnLink: RenderTurnLink = (turn) => (
    <TurnJumpLink
      key={turn.turnId}
      turn={turn}
      conversationNumber={
        conversations.length > 1
          ? conversations.findIndex((conversation) => conversation.id === turn.conversationId) + 1
          : null
      }
      onJump={onJumpToTurn}
    />
  )

  // The reply a note is being written against, but only while writing it is what the reader is doing: a chip
  // left selected under another panel points at nothing they can see
  const notedTurnId = WRITES_NOTES[panels.sideTabId] ? noteTurnId : null

  // The turn jumped to, named only once its conversation is on screen, so the transcript moves as it arrives
  const jumpedTurnId = jumpedTo?.conversationId === detail.id ? jumpedTo.turnId : null

  return (
    // The conversation and everything read or written against it, laid out by the room there is
    <ConversationPanes
      panels={panels}
      transcript={
        <TranscriptPane
          conversation={detail}
          authorName={authorName}
          aboveStatement={conversationSwitch}
          firstNewTurnId={firstNewTurnId}
          // Only a conversation the grade is read from has words that stop counting partway; the switch already
          // says a whole one doesn't count
          countsUntil={countingWindow !== null && counts(detail.id) ? countingWindow.endedAt : null}
          onMarkUnreadFrom={onMarkUnreadFrom}
          onStartNote={startNoteOn}
          // The turn marked and kept in view, a note's reply ahead of a turn jumped to
          pointedAtTurnId={notedTurnId ?? jumpedTurnId}
        />
      }
      transcriptCount={conversations.length > 1 ? conversations.length : null}
      sidePanels={{
        grade: { count: null, panel: grading?.gradePanel },
        ai: { count: null, panel: grading?.aiPanel?.(renderTurnLink) },
        feedback: { count: null, panel: grading?.feedbackPanel },
        reference: {
          count: null,
          panel: (
            <ReferencePane
              statement={detail.statement}
              reference={detail.reference}
              isSplit={panels.isSplit}
              imageContext={IMAGE_CONTEXTS[detail.target.kind]}
            />
          ),
        },
        notes: {
          count: detail.notes.length === 0 ? null : detail.notes.length,
          panel: (
            <NotesPanel
              key={detail.id}
              sessionId={detail.id}
              notes={detail.notes}
              turns={detail.turns}
              turnId={noteTurnId}
              landingNoteId={landingNoteId}
              composerRef={composerRef}
              onTurnIdChange={onNoteTurnIdChange}
              listSync={listSync}
            />
          ),
        },
        config: {
          count: null,
          // Tied to the conversation, since the panel can stay mounted from one conversation to the next, and a
          // template left open would go on standing over the next one
          panel: <ExaminerConfigPanel key={detail.id} config={detail.examinerConfig} />,
        },
      }}
    />
  )
}
