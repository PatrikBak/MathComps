'use client'

import type { AreaEntry } from '@/components/features/hosted-competitions/model/hosted-competition-state'
import { clockEndsAt } from '@/components/features/hosted-competitions/model/hosted-competition-state'
import { SECOND_MS } from '@/components/shared/utils/time-units'
import { useNow } from '@/hooks/use-now'

import { findFirstUncountedTurnId } from '../model/defense-clock-boundary'
import type { Turn } from '../model/defense-types'

/**
 * What a competition adds to a defense conversation.
 */
type UseDefenseCompetitionModeResult = {
  /** Whether the entry's clock has run out, so nothing said from here counts towards it. */
  hasClockExpired: boolean
  /** The instant the clock is being read against, in epoch milliseconds. */
  now: number
  /** The first turn the clock no longer covers, which the line sits above; null when none is. */
  firstUncountedTurnId: string | null
}

/**
 * Reads where a defense stands against the competition entry it is being argued inside.
 *
 * Outside a competition every answer is the quiet one, so the caller can render off it either way.
 *
 * @param competition - The entry it is being argued inside, or null outside one.
 * @param turns - The conversation so far, oldest first.
 *
 * @returns What the competition adds.
 */
export function useDefenseCompetitionMode(
  competition: AreaEntry | null,
  turns: readonly Turn[]
): UseDefenseCompetitionModeResult {
  // When the entry stops counting, which an entry given up for the problems never started doing
  const endsAt = clockEndsAt(competition)

  // The clock the banner appears on, which has to move without anybody reloading. Held still where there
  // is no deadline to cross, a chat being left mounted after it closes
  const now = useNow(SECOND_MS, endsAt !== null)

  // Where the defense stands against the entry
  return {
    now,
    hasClockExpired: endsAt !== null && Date.parse(endsAt) <= now,
    firstUncountedTurnId: endsAt === null ? null : findFirstUncountedTurnId(turns, endsAt),
  }
}
