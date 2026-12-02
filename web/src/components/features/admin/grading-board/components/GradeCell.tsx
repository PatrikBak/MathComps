import { Check, Hand } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { formatScore } from '@/components/features/hosted-competitions/model/hosted-competition-score'
import { FOCUS_RING_CLASS } from '@/components/shared/components/Button'
import { cn } from '@/components/shared/utils/css-utils'
import { OPEN_ID_ATTRIBUTE } from '@/hooks/use-focus-return'

import { type Grade, scoreOf } from '../../grades/model/grade-types'
import { useClaimLabel } from '../hooks/use-claim-label'
import type { GradeClaim } from '../model/grading-types'

/**
 * Props for the {@link GradeCell} component.
 */
type GradeCellProps = {
  /** The student and problem, by their pair key. */
  pairId: string
  /** How many conversations the student held about the problem. */
  conversationCount: number
  /** The grade given; null while none is. */
  grade: Grade | null
  /** Who holds it to grade; null while nobody does. */
  claim: GradeClaim | null
  /** Opens a pair, by its key. */
  onOpen: (key: string) => void
}

/**
 * One student on one problem: nothing to grade, waiting for a grade, pre-graded, or final. A held one carries a
 * raised hand in a tinted frame, indigo while the reader holds it and grey while another grader does. The hand
 * stands in place of the question mark, or beside the mark, and hovering names the holder.
 */
export function GradeCell({ pairId, conversationCount, grade, claim, onOpen }: GradeCellProps) {
  // Grading copy
  const t = useTranslations('admin.grading.grid')

  // Words naming who holds a grade
  const claimLabel = useClaimLabel()

  // Never discussed, so there is nothing to read and nothing to grade
  if (conversationCount === 0) return <span className="text-muted/50">–</span>

  // The score, while there is a mark to score
  const score = scoreOf(grade)

  // Who holds it, in words; null while nobody does
  const holderLabel = claim === null ? null : claimLabel(claim)

  // The cell, opening the pair
  return (
    <button
      type="button"
      onClick={() => onOpen(pairId)}
      // Named so closing the dialog can put focus back on whichever pair was last open
      {...OPEN_ID_ATTRIBUTE.stamp(pairId)}
      // Who holds it, on hover
      title={holderLabel ?? undefined}
      className={cn(
        'inline-flex min-h-6 min-w-7 items-center justify-center gap-1 rounded px-1 tabular-nums sm:min-h-8 sm:min-w-16 sm:rounded-md sm:px-2',
        'transition-colors hover:bg-foreground/10',
        FOCUS_RING_CLASS,
        score === null &&
          'text-muted outline-1 -outline-offset-1 outline-dashed outline-foreground/20',
        score !== null && grade?.isFinal !== true && 'text-muted-foreground',
        grade?.isFinal === true && 'font-semibold text-foreground',
        claim !== null && 'outline-1 -outline-offset-1 outline-solid',
        claim?.isOwn === true && 'bg-focus/15 outline-focus/70 hover:bg-focus/25',
        claim?.isOwn === false && 'bg-muted/10 text-muted outline-muted/30'
      )}
    >
      {/* The mark, or a question mark while there is none and nobody holds it */}
      {score !== null ? formatScore(score) : claim === null && '?'}

      {/* The raised hand of whoever holds it, in place of the question mark or beside the mark */}
      {claim !== null && (
        <Hand
          size={score === null ? 15 : 12}
          aria-hidden
          className={cn('shrink-0', claim.isOwn ? 'text-focus-light' : 'text-muted')}
        />
      )}

      {/* Final */}
      {grade?.isFinal === true && (
        <Check size={14} strokeWidth={3} className="text-success" aria-label={t('final')} />
      )}

      {/* The holder, read out, since the hand only shows that somebody holds it */}
      {holderLabel !== null && <span className="sr-only">{holderLabel}</span>}
    </button>
  )
}
