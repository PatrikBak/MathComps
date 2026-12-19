import { useAddressedDisclosure } from '@/hooks/use-addressed-disclosure'

import type { SchoolYearRun } from '../model/hosted-competition-state'
import { roundToShow } from '../model/hosted-competition-state'
import type { HostedCompetitionGroup } from '../model/hosted-competition-types'
import { ROUND_PARAM } from '../services/hosted-competition-routes'

/**
 * The round the board is on, with the school year it belongs to.
 */
export type ShownRound = {
  /** The round. */
  round: HostedCompetitionGroup
  /** The school year holding it. */
  year: SchoolYearRun
}

/**
 * The options of {@link useShownRound}.
 */
type UseShownRoundOptions = {
  /** Every school year on the board, the newest first. */
  years: SchoolYearRun[]
  /** The instant the rounds' dates are read against, in epoch milliseconds. */
  now: number
}

/**
 * What {@link useShownRound} hands back.
 */
type UseShownRoundResult = {
  /** The round the board is on; undefined while nothing graded is announced. */
  shown: ShownRound | undefined
  /** The slug of the round the address names; null while it names none. */
  addressedSlug: string | null
  /** Moves the board to another round, by its slug, and puts it on the address. */
  pick: (slug: string) => void
  /** Moves the board to another school year, on the round that year opens on by itself. */
  pickYear: (year: SchoolYearRun) => void
}

/**
 * The round the board is on: the one the reader picked, as the address names it, else the one the board
 * opens on by itself.
 *
 * @param options - Every school year on the board, and the instant its dates are read against.
 *
 * @returns The round shown, and the ways to move to another round or school year.
 */
export function useShownRound({ years, now }: UseShownRoundOptions): UseShownRoundResult {
  // Which round the reader picked, as the address names it
  const pickedRound = useAddressedDisclosure(ROUND_PARAM)

  // Every graded round, in the order they run
  const allRounds = years.toReversed().flatMap((year) => year.groups)

  // The round showing: the one picked, else the one the board opens on
  const round =
    allRounds.find((group) => group.slug === pickedRound.openedValue) ?? roundToShow(allRounds, now)

  // The school year holding it
  const year = years.find((candidate) => candidate.groups.some((group) => group === round))

  // The round and its year, which only exist together
  const shown = round === undefined || year === undefined ? undefined : { round, year }

  // A function which moves the board to a school year, on the round that year opens on by itself
  const pickYear = (target: SchoolYearRun) => {
    // The year the board is on already, so there is nowhere to move
    if (target.startYear === year?.startYear) {
      return
    }

    // The round that year opens on
    const opening = roundToShow(target.groups, now)

    // That round, picked
    if (opening !== undefined) {
      pickedRound.open(opening.slug)
    }
  }

  // A function which moves the board to a round
  const pick = pickedRound.open

  // The round shown, the round the address names, and the two ways to move
  return { shown, addressedSlug: pickedRound.openedValue, pick, pickYear }
}
