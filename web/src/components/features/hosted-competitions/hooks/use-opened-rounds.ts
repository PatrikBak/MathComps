'use client'

import { useState } from 'react'

import { useKeepInPlace } from '@/hooks/use-keep-in-place'
import { useKeyedState } from '@/hooks/use-keyed-state'

import { ROUND_ATTRIBUTE } from '../constants/round-list-attributes'
import { derivePhase } from '../model/hosted-competition-state'
import type { HostedCompetitionGroup } from '../model/hosted-competition-types'
import type { ShownRound } from './use-shown-round'

/**
 * The options of {@link useOpenedRounds}.
 */
type UseOpenedRoundsOptions = {
  /** The round the board is on, whose school year the list draws. */
  shown: ShownRound | undefined
  /** The slug of the round the address names; null while it names none. */
  addressedSlug: string | null
  /** The instant the rounds' phases are read against, in epoch milliseconds. */
  now: number
  /** Moves the board to the round a slug names, and puts it on the address. */
  pick: (slug: string) => void
}

/**
 * What {@link useOpenedRounds} hands back.
 */
type UseOpenedRoundsResult = {
  /** Tells whether a round is open in the list; false past either end of a part, where there is no round. */
  isOpen: (group: HostedCompetitionGroup | undefined) => boolean
  /** Opens a round, or folds it, leaving every other round and the pressed round's place as they were. */
  toggle: (slug: string) => void
}

/**
 * Which rounds of the list are open. Each opens and folds on its own, and the rounds taking entries and the one
 * the board is on start open. A school year the board moves to starts over the same way. A round the address comes to
 * name, as a step back through history can make it, opens beside the others.
 *
 * @param options - The round the board is on, the one the address names, the instant to read phases against, and the
 * way to pick a round.
 *
 * @returns Which rounds are open, and the way to open or fold one.
 */
export function useOpenedRounds({
  shown,
  addressedSlug,
  now,
  pick,
}: UseOpenedRoundsOptions): UseOpenedRoundsResult {
  // The rounds of the shown year taking entries, and the round shown
  const startOpen = [
    ...new Set([
      ...(shown?.year.groups ?? [])
        .filter((group) => derivePhase(group, now) === 'open')
        .map((group) => group.slug),
      ...(shown === undefined ? [] : [shown.round.slug]),
    ]),
  ]

  // The slugs of the open rounds, which a move to another school year puts back to the start
  const [openedSlugs, setOpenedSlugs] = useKeyedState(shown?.year.startYear, startOpen)

  // The round the address named last
  const [lastAddressedSlug, setLastAddressedSlug] = useState(addressedSlug)

  // The address naming another round, or none
  if (addressedSlug !== lastAddressedSlug) {
    // The round the address names from now on
    setLastAddressedSlug(addressedSlug)

    // The round opened, if the board is on it and has it folded
    if (shown?.round.slug === addressedSlug && !openedSlugs.includes(addressedSlug)) {
      setOpenedSlugs([...openedSlugs, addressedSlug])
    }
  }

  // A function which tells whether a round is open
  const isOpen = (group: HostedCompetitionGroup | undefined) =>
    group !== undefined && openedSlugs.includes(group.slug)

  // A function which holds a pressed round where it stands on the screen
  const keepInPlace = useKeepInPlace()

  // A function which opens a round, or folds it
  const toggle = (slug: string) => {
    // The round's block, drawn whether the round is open or folded
    const block = document.querySelector<HTMLElement>(ROUND_ATTRIBUTE.selectorFor(slug))

    // The block stays where it is on screen, whatever happens under it
    if (block !== null) {
      keepInPlace(block)
    }

    // Folded where open
    if (openedSlugs.includes(slug)) {
      // The round left out of the open ones
      setOpenedSlugs(openedSlugs.filter((opened) => opened !== slug))

      // A fold puts nothing on the address
      return
    }

    // Opened where folded
    setOpenedSlugs([...openedSlugs, slug])

    // And put on the address
    pick(slug)
  }

  // Which rounds are open, and the way to open or fold one
  return { isOpen, toggle }
}
