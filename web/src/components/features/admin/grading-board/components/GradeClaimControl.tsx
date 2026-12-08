'use client'

import { Hand, X } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { Button } from '@/components/shared/components/Button'
import { focusIfDropped } from '@/components/shared/utils/focus-utils'

import { claimOf } from '../../grades/model/grade-cell'
import { IS_FINAL } from '../../grades/model/grade-types'
import { useClaimLabel } from '../hooks/use-claim-label'
import { useGradeClaim } from '../hooks/use-grade-claim'
import type { GradeSummary } from '../model/grading-types'

/**
 * Props for the {@link GradeClaimControl} component.
 */
type GradeClaimControlProps = {
  /** The open pair's grade, with whoever holds it. */
  summary: GradeSummary
}

/**
 * Who grades the open answer: a raised-hand button taking it while nobody holds it, an indigo chip saying the reader
 * holds it with a cross releasing it, and a grey chip with the other grader's name and a raised hand while they do.
 * A final grade has nobody left to grade it, so it shows nothing. The words show at every width, since the icons
 * alone don't say any of this.
 */
export function GradeClaimControl({ summary }: GradeClaimControlProps) {
  // Claim copy
  const t = useTranslations('admin.grading.claim')

  // Words naming who holds a grade
  const claimLabel = useClaimLabel()

  // Taking grades and releasing them
  const { claim, release } = useGradeClaim()

  // Nobody grades a final grade any more
  if (IS_FINAL[summary.cell.kind]) return null

  // The student and problem the grade belongs to
  const pair = { userId: summary.userId, problemId: summary.problemId }

  // Who holds the grade; null while nobody does
  const currentClaim = claimOf(summary.cell)

  // Nobody holds it, so the reader can take it
  if (currentClaim === null) {
    return (
      <Button
        // Takes the focus left behind when the release button went away
        ref={focusIfDropped}
        variant="ghost"
        size="sm"
        className="shrink-0 gap-1.5 px-2"
        onClick={() => claim(pair)}
      >
        <Hand size={16} aria-hidden />
        {t('claim')}
      </Button>
    )
  }

  // The reader holds it, so they can release it
  if (currentClaim.isOwn) {
    return (
      <span className="flex shrink-0 items-center gap-1 rounded-lg bg-focus/tint py-1 pr-1 pl-2.5 text-sm font-medium text-foreground">
        {claimLabel(currentClaim)}
        <Button
          // Takes the focus left behind when the claim button went away
          ref={focusIfDropped}
          variant="ghost"
          size="iconSm"
          aria-label={t('release')}
          title={t('release')}
          onClick={() => release(pair)}
          className="text-muted-foreground hover:bg-focus/tint-strong"
        >
          <X size={14} aria-hidden />
        </Button>
      </span>
    )
  }

  // Another grader holds it, named on a grey chip
  return (
    <p className="flex min-w-0 items-center gap-1 rounded-lg bg-wash-strong px-2 py-1.5 text-xs text-muted-foreground sm:gap-1.5 sm:px-2.5 sm:text-sm">
      <Hand size={14} aria-hidden className="shrink-0" />
      <span className="max-w-24 truncate sm:max-w-40">{claimLabel(currentClaim)}</span>
    </p>
  )
}
