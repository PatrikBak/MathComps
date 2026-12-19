'use client'

import { useTranslations } from 'next-intl'

import { useHostedStats } from '../hooks/use-hosted-stats'
import type { HostedCompetitionGroup } from '../model/hosted-competition-types'
import { schoolYearTotals } from '../model/school-year-totals'

/**
 * Props for the {@link FinishedRoundsTotals} component.
 */
type FinishedRoundsTotalsProps = {
  /** The finished rounds of the school year the list shows. */
  groups: HostedCompetitionGroup[]
  /** The calendar year that school year starts in. */
  startYear: number
}

/**
 * What the finished rounds of a school year left behind, said as a sentence with its numbers standing out. It
 * is not drawn until the server has counted them.
 */
export function FinishedRoundsTotals({ groups, startYear }: FinishedRoundsTotalsProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // What the server counted for the finished groups
  const stats = useHostedStats()

  // The school year's totals, once there is something to say
  const totals = schoolYearTotals({ groups, startYear, stats })

  // Nothing to say yet
  if (totals === null) {
    return null
  }

  return (
    <p className="px-3 pb-2 text-sm text-muted-foreground">
      {t.rich('finishedRoundsTotals', {
        ...totals,
        n: (chunks) => <span className="font-semibold tabular-nums text-foreground">{chunks}</span>,
      })}
    </p>
  )
}
