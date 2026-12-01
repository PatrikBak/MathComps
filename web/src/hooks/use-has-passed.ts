'use client'

import { useState } from 'react'

import { SECOND_MS } from '@/components/shared/utils/time-units'

import { useNow } from './use-now'

/**
 * Whether an instant has passed, read again every second until it has.
 *
 * Built on {@link useNow}, so a caller must not render anything derived from it until the browser has taken over.
 *
 * @param instant - The instant, as an ISO-8601 string.
 *
 * @returns Whether it has passed.
 */
export function useHasPassed(instant: string): boolean {
  // Whether the clock is ticking
  const [isTicking, setIsTicking] = useState(true)

  // The current instant, as of the last tick
  const now = useNow(SECOND_MS, isTicking)

  // Whether the instant is behind the current one
  const hasPassed = Date.parse(instant) <= now

  // The tick running exactly while the instant lies ahead
  if (hasPassed === isTicking) {
    // Stopped once it has passed, started again for an instant moved ahead
    setIsTicking(!hasPassed)
  }

  // Whether it has passed, as of the last tick
  return hasPassed
}
