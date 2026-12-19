'use client'

import { useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { assertNever } from '@/components/shared/utils/assert-never'

import { derivePhase } from '../model/hosted-competition-state'
import type { HostedCompetitionGroup } from '../model/hosted-competition-types'
import { useHostedStats } from './use-hosted-stats'
import { useRemainingLabel } from './use-remaining-label'

/**
 * A function which draws where one round of the list stands: the time left while it takes entries, that it is
 * still being marked once it is over, and nothing for a round in any other phase, whose window already says it.
 */
export type RoundStatusOf = (group: HostedCompetitionGroup) => ReactNode

/**
 * Gives the way to say where a round of the list stands.
 *
 * @param now - The instant the rounds' clocks are read against, in epoch milliseconds.
 *
 * @returns A function drawing one round's status, or null where there is nothing to say.
 */
export function useRoundStatus(now: number): RoundStatusOf {
  // Competitions copy
  const t = useTranslations('competitions')

  // Wording for how long is left
  const remainingLabel = useRemainingLabel()

  // What the server says about the finished rounds
  const stats = useHostedStats()

  // A function which draws one round's status
  const statusOf: RoundStatusOf = (group) => {
    // Where the round sits in its own life
    const phase = derivePhase(group, now)

    // What each phase has to say
    switch (phase) {
      // Never on the calendar, so never in the list
      case 'practice':
        return null

      // Announced, which its window already says
      case 'upcoming':
        return null

      // Taking entries, with the time running out
      case 'open':
        // The time left, for a round that has a closing instant
        return group.closesAt === null ? null : (
          <span className="font-medium text-brand-light">
            {t('closesIn', { remaining: remainingLabel(group.closesAt, now) })}
          </span>
        )

      // Over, which its window already says
      case 'closed':
        // Its marking, said only while the server still has a problem of it waiting on its final mark
        return stats !== undefined && stats.groupsBeingMarked.includes(group.slug) ? (
          <span className="text-muted">{t('resultsPending')}</span>
        ) : null

      // Every phase is handled above
      default:
        return assertNever(phase)
    }
  }

  // The way to say where a round stands
  return statusOf
}
