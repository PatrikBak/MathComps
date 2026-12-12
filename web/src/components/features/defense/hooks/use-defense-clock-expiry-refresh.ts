'use client'

import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'

import { invalidateDefenseLists } from './defense-cache'

/**
 * Reads every defense query again once a competition entry's clock has run out. What every defense read says
 * depends on whether the clock still runs, so each is read again then, whether the clock runs out with the chat open
 * or before it opened.
 *
 * @param hasClockExpired - Whether the entry's clock has run out.
 */
export function useDefenseClockExpiryRefresh(hasClockExpired: boolean): void {
  // The query cache
  const queryClient = useQueryClient()

  // Read everything again when the clock runs out
  useEffect(() => {
    // Only once the clock has run out
    if (hasClockExpired) {
      invalidateDefenseLists(queryClient)
    }
  }, [hasClockExpired, queryClient])
}
