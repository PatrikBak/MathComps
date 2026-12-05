import { Check, Hand } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { formatScore } from '@/components/features/hosted-competitions/model/hosted-competition-score'
import { FOCUS_RING_CLASS } from '@/components/shared/components/Button'
import { cn } from '@/components/shared/utils/css-utils'
import { OPEN_ID_ATTRIBUTE } from '@/hooks/use-focus-return'

import { claimOf } from '../../grades/model/grade-cell'
import { IS_FINAL, pairKey, scoreOf } from '../../grades/model/grade-types'
import { useClaimLabel } from '../hooks/use-claim-label'
import type { GradeSummary } from '../model/grading-types'

/**
 * Props for the {@link GradeCell} component.
 */
type GradeCellProps = {
  /**
   * The student on the problem: how many conversations they held about it, and their grade; undefined where the
   * board lists none.
   */
  summary: GradeSummary | undefined
  /** Opens a pair, by its key. */
  onOpen: (key: string) => void
}

/**
 * What the board's grid shows for one student on one problem: nothing to grade, waiting for a grade, pre-graded, or
 * final. A held one carries a raised hand in a tinted frame, indigo while the reader holds it and grey while another
 * grader does. The hand stands in place of the question mark, or beside the mark, and hovering names the holder.
 */
export function GradeCell({ summary, onOpen }: GradeCellProps) {
  // Grading copy
  const t = useTranslations('admin.grading.grid')

  // Words naming who holds a grade
  const claimLabel = useClaimLabel()

  // Never discussed, so there is nothing to read and nothing to grade
  if (summary === undefined || summary.conversationCount === 0) {
    return <span className="text-muted/50">–</span>
  }

  // The student and problem, by their pair key
  const pairId = pairKey(summary.userId, summary.problemId)

  // Where the grade stands on the board
  const { cell } = summary

  // Whether the grade is final
  const isFinal = IS_FINAL[cell.kind]

  // The score, while there is a mark to score
  const score = scoreOf(cell.grade)

  // Who holds the grade; null while nobody does
  const claim = claimOf(cell)

  // Who holds the grade, in words; null while nobody does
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
        score !== null && !isFinal && 'text-muted-foreground',
        isFinal && 'font-semibold text-foreground',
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
      {isFinal && (
        <Check size={14} strokeWidth={3} className="text-success" aria-label={t('final')} />
      )}

      {/* The holder, read out, since the hand only shows that somebody holds it */}
      {holderLabel !== null && <span className="sr-only">{holderLabel}</span>}
    </button>
  )
}
