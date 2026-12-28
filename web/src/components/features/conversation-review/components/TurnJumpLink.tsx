'use client'

import { useTranslations } from 'next-intl'

import { turnNameOf } from '@/components/features/defense/model/defense-conversation-model'
import { Button } from '@/components/shared/components/Button'
import { assertNever } from '@/components/shared/utils/assert-never'

import type { LinkedTurn } from '../model/conversation-detail'

/**
 * Props for the {@link TurnJumpLink} component.
 */
type TurnJumpLinkProps = {
  /** The turn linked to. */
  turn: LinkedTurn
  /** Which of the author's conversations holds it, 1-based; null where they held only one. */
  conversationNumber: number | null
  /** Shows the turn. */
  onJump: (turn: LinkedTurn) => void
}

/**
 * A link to one turn of an author's conversations: Mathilda's by the reply number the transcript shows, and the
 * student's by the number of the reply that answered it.
 */
export function TurnJumpLink({ turn, conversationNumber, onJump }: TurnJumpLinkProps) {
  // Shared conversation-dialog copy
  const t = useTranslations('conversationReview')

  // Notes copy, which names a reply by its number
  const tNotes = useTranslations('conversationReview.notes')

  // Whose turn it is and its number
  const { role, number } = turnNameOf(turn.sequence)

  // A function which names the turn by who wrote it
  const describeTurn = () => {
    // Named by whose it is
    switch (role) {
      // Each author's own word for the number
      case 'examiner':
        return tNotes('reply', { sequence: number })
      case 'candidate':
        return t('messageNumber', { number })

      // Every author is handled above
      default:
        return assertNever(role)
    }
  }

  return (
    <Button
      variant="link"
      size="sm"
      className="gap-1.5 py-1 text-xs tabular-nums"
      onClick={() => onJump(turn)}
    >
      {/* Which conversation, where there are several */}
      {conversationNumber !== null && (
        <span className="text-muted">
          {t('conversationNumber', { number: conversationNumber })}
        </span>
      )}

      {/* Which turn */}
      <span>{describeTurn()}</span>
    </Button>
  )
}
