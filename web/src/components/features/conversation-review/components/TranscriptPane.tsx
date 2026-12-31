'use client'

import { useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { ProblemBand } from '@/components/domain/problem/ProblemBand'
import { DefenseTranscript } from '@/components/features/defense/components/DefenseTranscript'
import { findFirstUncountedTurnId } from '@/components/features/defense/model/defense-clock-boundary'
import { MATHILDA_NAME } from '@/constants/mathilda'

import { useConversationTranscript } from '../hooks/use-conversation-transcript'
import type { ConversationDetail } from '../model/conversation-detail'
import { AuthorVerdict } from './AuthorVerdict'
import { TurnAttemptsModal } from './TurnAttemptsModal'

/**
 * Props for the {@link TranscriptPane} component.
 */
type TranscriptPaneProps = {
  /** The conversation being read. */
  conversation: ConversationDetail
  /** The name the conversation's author goes by. */
  authorName: string
  /** Whatever stands above the problem. */
  aboveStatement: ReactNode
  /** The first turn left to read since the reader's last pass; null while nothing marks one. */
  firstNewTurnId: string | null
  /** When what the author says stops counting toward a grade; null where nothing stops it. */
  countsUntil: string | null
  /** Picks the conversation up again from one of its turns. */
  onMarkUnreadFrom: (turnId: string) => void
  /** Starts a note about one of the examiner's replies. */
  onStartNote: (turnId: string) => void
  /** The turn marked and kept in view; null when none is. */
  pointedAtTurnId: string | null
}

/**
 * A conversation as a reviewer reads it: the problem, re-readable above it, and every turn with Mathilda's
 * replies numbered, so anything written about one can name it. A turn says how long it took its author wherever
 * that was measured, a reply that kept its drafts opens them, and what the conversation's author said about it
 * closes the conversation. Where the author is graded, a line marks where their words stop counting.
 * Nothing in it can be rewound or reported, since those are the author's own.
 */
export function TranscriptPane({
  conversation,
  authorName,
  aboveStatement,
  firstNewTurnId,
  countsUntil,
  onMarkUnreadFrom,
  onStartNote,
  pointedAtTurnId,
}: TranscriptPaneProps) {
  // Shared conversation-dialog copy
  const t = useTranslations('conversationReview')

  // Notes copy
  const tNotes = useTranslations('conversationReview.notes')

  // Where the reading stops, drawn only where it has read turns above it: over the whole conversation it
  // would separate nothing, and it would land where a rule between the statement and the transcript goes
  const newSince =
    firstNewTurnId === null || firstNewTurnId === conversation.turns[0]?.id
      ? null
      : { turnId: firstNewTurnId, label: t('unreadDivider') }

  // The first turn said after the author's words stopped counting, null where none was
  const firstUncountedTurnId =
    countsUntil === null ? null : findFirstUncountedTurnId(conversation.turns, countsUntil)

  // Where the author's words stop counting, drawn above the first turn past it
  const countsUntilLine =
    firstUncountedTurnId === null
      ? null
      : { turnId: firstUncountedTurnId, label: t('countsUntilDivider') }

  // What each turn carries beyond its text, and the drafts being read
  const { reports, draftCounts, turnDurationsMs, openDrafts, readDrafts, closeDrafts } =
    useConversationTranscript(conversation)

  // Whether the conversation's examiner checked how a reply addresses its author. The check came with its own
  // note, so settings holding no gendered-address note ran without it
  const isAddressChecked = conversation.examinerConfig.notes?.genderedAddress !== undefined

  return (
    // Allowed to shrink below its widest line, so a long one can't push the side panels out of the dialog
    <div className="flex min-h-0 min-w-0 flex-1 flex-col">
      {/* Whatever stands above the problem */}
      {aboveStatement}

      {/* The problem, re-readable above the conversation */}
      <ProblemBand statement={conversation.statement} height="shared" />

      {/* What was said */}
      <DefenseTranscript
        turns={conversation.turns}
        conversationKey={conversation.id}
        reports={reports}
        // How each reply was arrived at, offered only on the replies that kept their drafts
        draftsMark={{
          label: (draftCount) => t('attempts.open', { draftCount }),
          draftCounts,
          onOpen: readDrafts,
        }}
        turnDurationsMs={turnDurationsMs}
        // The drawings Mathilda was handed in place of each page, so a reviewer sees what she read
        showsDrawings
        // A reviewer takes no turn in the conversation, so nothing stands under the newest one
        afterTurns={null}
        footer={
          <AuthorVerdict
            feedback={conversation.feedback}
            reports={conversation.reports}
            turns={conversation.turns}
          />
        }
        // At the first turn left to read, which is the top where nothing marks one
        openingTurnId={firstNewTurnId ?? conversation.turns[0]?.id ?? null}
        // Where the words stop counting, then where the reading stopped, stacked in that order on a shared turn
        dividers={[countsUntilLine, newSince].filter((divider) => divider !== null)}
        // Where the next pass through it starts is the reader's to move, reply by reply
        unreadMark={{ label: t('markUnreadFromTurn'), onMark: onMarkUnreadFrom }}
        // A note about one of the examiner's replies can be started from the reply itself
        noteMark={{ label: tNotes('writeOnTurn'), onMark: onStartNote }}
        pointedAtTurnId={pointedAtTurnId}
        // Whose turn each is: Mathilda's under her name, the author's under theirs
        roleLabels={{
          examiner: MATHILDA_NAME,
          candidate: authorName,
        }}
        isThinking={false}
        onRewindTurn={null}
        onReportTurn={null}
        onPraiseTurn={null}
        showReplyNumbers
      />

      {/* Whichever reply's drafts are being read, over whatever layout is underneath */}
      <TurnAttemptsModal
        attempts={openDrafts}
        isAddressChecked={isAddressChecked}
        onClose={closeDrafts}
      />
    </div>
  )
}
