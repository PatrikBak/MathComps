'use client'

import { useWindowEvent } from '@mantine/hooks'
import type { RefObject } from 'react'
import { useCallback, useEffect, useRef, useState } from 'react'

import { scrollToWindowTop } from '@/components/shared/utils/dom-utils'

import { ROUND_ATTRIBUTE } from '../constants/round-list-attributes'

/**
 * The options of {@link useRevealAddressedRound}.
 */
type UseRevealAddressedRoundOptions = {
  /** The slug of the round the address names; null while it names none. */
  slug: string | null
  /** Whether everything the list draws has arrived, so nothing coming later moves its rounds. */
  isListComplete: boolean
}

/**
 * Brings the round a link names to the top of the window when the list first shows, since the list holds every round
 * of the school year and the one named can sit far down it. A round near the end gets there too, the list made taller
 * for it.
 *
 * When the rest of the list arrives, the round is held at the top while lines are drawn above it. A reader who has
 * moved the page keeps their place.
 *
 * @param options - The round the address names, and whether the list is complete.
 *
 * @returns The ref of the list.
 */
export function useRevealAddressedRound({
  slug,
  isListComplete,
}: UseRevealAddressedRoundOptions): RefObject<HTMLDivElement | null> {
  // The list
  const listRef = useRef<HTMLDivElement>(null)

  // The round the address named as the list first showed, which is the one a link names
  const [linkedSlug] = useState(slug)

  // How far down the page the window stands while the reader has not moved it, null once they have
  const untouchedScrollRef = useRef<number | null>(0)

  // A function which notes that the reader has moved the page, once the window stands somewhere else
  const noteReaderMove = useCallback(() => {
    // The least move that counts, in pixels of the page. Firefox can settle a scroll one pixel of the screen away,
    // which is a few of the page's once the page is zoomed far out
    const LEAST_MOVE_PX = 4

    // Where the window would stand untouched
    const untouched = untouchedScrollRef.current

    // The window somewhere else now
    if (untouched !== null && Math.abs(window.scrollY - untouched) >= LEAST_MOVE_PX) {
      untouchedScrollRef.current = null
    }
  }, [])

  // The reader's move noted on every scroll. The browser moves the window by itself as lines are drawn above, so where
  // the window stands at that moment does not tell whether the reader moved it
  useWindowEvent('scroll', noteReaderMove)

  // A scroll made while the list is off screen goes unheard, so the window is checked as the list comes on screen
  useEffect(noteReaderMove, [noteReaderMove])

  // Land on the round as the list first shows, and again once the list is complete, which holds the round there
  useEffect(() => {
    // No link to follow, or the reader has moved the page
    if (linkedSlug === null || untouchedScrollRef.current === null) {
      return
    }

    // The round's block, drawn whether the round is open or folded
    const block = document.querySelector<HTMLElement>(ROUND_ATTRIBUTE.selectorFor(linkedSlug))

    // The list does not draw the round
    if (block === null || listRef.current === null) {
      return
    }

    // The round brought to the top
    scrollToWindowTop(block, listRef.current)

    // The window stands there until the reader moves it
    untouchedScrollRef.current = window.scrollY
  }, [linkedSlug, isListComplete])

  // The list's ref
  return listRef
}
