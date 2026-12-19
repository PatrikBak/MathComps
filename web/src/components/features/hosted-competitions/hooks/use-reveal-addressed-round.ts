'use client'

import { useEffect, useRef } from 'react'

import { ROUND_ATTRIBUTE } from '../constants/round-list-attributes'

/**
 * Brings the round the address names into view when the list first shows, since the list holds every round of
 * the school year and the one a link names can sit far down it.
 *
 * It happens once. A reader who has already moved the page keeps their place.
 *
 * @param slug - The slug of the round the address names; null while it names none.
 */
export function useRevealAddressedRound(slug: string | null): void {
  // Whether the list has been shown to the reader yet
  const hasShownRef = useRef(false)

  // Land on the round, the first time the list is on screen
  useEffect(() => {
    // Shown already, so the reader's own scrolling and presses decide where the page is
    if (hasShownRef.current) {
      return
    }

    // The list is on screen now
    hasShownRef.current = true

    // No link to follow, or the reader has moved the page already
    if (slug === null || window.scrollY !== 0) {
      return
    }

    // The round's block, drawn whether the round is open or folded
    const block = document.querySelector<HTMLElement>(ROUND_ATTRIBUTE.selectorFor(slug))

    // Instant, against the smooth scrolling the stylesheet sets. The block's scroll margin clears the sticky
    // header
    block?.scrollIntoView({ block: 'start', behavior: 'instant' })
  }, [slug])
}
