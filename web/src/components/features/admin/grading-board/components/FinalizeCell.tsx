import { Check, CheckCheck } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { FOCUS_RING_CLASS } from '@/components/shared/components/Button'
import { assertNever } from '@/components/shared/utils/assert-never'
import { cn } from '@/components/shared/utils/css-utils'

import type { ColumnToFinalize } from '../hooks/use-column-finalizing'
import type { ColumnFinality } from '../model/grading-board'
import type { GradingProblem } from '../model/grading-types'

/**
 * Props for the {@link FinalizeCell} component.
 */
type FinalizeCellProps = {
  /** The problem whose column this is. */
  problem: GradingProblem
  /** Where the column stands on being made final. */
  finality: ColumnFinality
  /** Asks to make a problem's column final. */
  onFinalize: (column: ColumnToFinalize) => void
}

/**
 * One problem's column, under its last pair: a button with how many marks it would make final, a check once every
 * pair in it is final, or a dash while it has no mark that can be made final yet.
 */
export function FinalizeCell({ problem, finality, onFinalize }: FinalizeCellProps) {
  // Grading copy
  const t = useTranslations('admin.grading.grid')

  // Which state the column is in
  switch (finality.kind) {
    // Marks to make final
    case 'ready':
      return (
        <button
          type="button"
          onClick={() => onFinalize({ problem, column: finality })}
          aria-label={t('makeColumnFinal', {
            number: problem.number,
            count: finality.userIds.length,
          })}
          className={cn(
            'inline-flex min-h-6 min-w-7 items-center justify-center gap-1 rounded px-1 tabular-nums sm:min-h-8 sm:min-w-16 sm:rounded-md sm:px-2',
            'bg-foreground/5 text-muted-foreground transition-colors hover:bg-foreground/10 hover:text-foreground',
            FOCUS_RING_CLASS
          )}
        >
          {finality.userIds.length}
          <CheckCheck size={14} strokeWidth={2.5} className="hidden sm:block" aria-hidden />
        </button>
      )

    // Every pair final
    case 'done':
      return (
        <Check
          size={14}
          strokeWidth={3}
          className="inline-block text-success"
          aria-label={t('columnFinal', { number: problem.number })}
        />
      )

    // No mark that can be made final yet
    case 'idle':
      return <span className="text-muted/50">–</span>

    // Every state is handled above
    default:
      return assertNever(finality)
  }
}
