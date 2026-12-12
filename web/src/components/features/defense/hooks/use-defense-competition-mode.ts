'use client'

import type { AreaEntry } from '@/components/features/hosted-competitions/model/hosted-competition-state'
import { clockEndsAt } from '@/components/features/hosted-competitions/model/hosted-competition-state'
import { SECOND_MS } from '@/components/shared/utils/time-units'
import { useNow } from '@/hooks/use-now'

import { findFirstUncountedTurnId } from '../model/defense-clock-boundary'
import type { Turn } from '../model/defense-types'
import { useDefenseClockExpiryRefresh } from './use-defense-clock-expiry-refresh'

/**
 * The competition entry a defense is argued inside, and the conversation so far.
 */
type UseDefenseCompetitionModeOptions = {
  /** The competition entry the conversation is argued inside, or null outside one. */
  competition: AreaEntry | null
  /** The conversation so far, oldest first. */
  turns: readonly Turn[]
}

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
 * Reads where a defense stands against the competition entry it is being argued inside, and reads every defense
 * query again once the entry's clock has run out.
 *
 * Outside a competition every answer is the quiet one, so the caller can render off it either way.
 *
 * @param options - The entry and the conversation argued inside it.
 *
 * @returns What the competition adds.
 */
export function useDefenseCompetitionMode({
  competition,
  turns,
}: UseDefenseCompetitionModeOptions): UseDefenseCompetitionModeResult {
  // When the entry stops counting, which an entry given up for the problems never started doing
  const endsAt = clockEndsAt(competition)

  // The clock the banner appears on, which has to move without anybody reloading. Held still where there
  // is no deadline to cross, a chat being left mounted after it closes
  const now = useNow(SECOND_MS, endsAt !== null)

  // Whether the entry's clock has run out
  const hasClockExpired = endsAt !== null && Date.parse(endsAt) <= now

  // Every defense read asked again once the clock has run out
  useDefenseClockExpiryRefresh(hasClockExpired)

  // Where the defense stands against the entry
  return {
    now,
    hasClockExpired,
    firstUncountedTurnId: endsAt === null ? null : findFirstUncountedTurnId(turns, endsAt),
  }
}
