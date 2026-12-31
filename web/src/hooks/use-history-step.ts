'use client'

import { useWindowEvent } from '@mantine/hooks'
import { useEffect } from 'react'

/**
 * Runs a callback when a step back or forward through history lands on the page, the address already the one the step
 * lands on.
 *
 * Next keeps a page the reader leaves, hidden and listening for nothing, and shows it again while the step's event is
 * still being handled. A listener put back at that moment misses that event, so the page also looks for one as it
 * shows.
 *
 * A page Next has to fetch for the step, as after a reload, shows only once the event is over. The callback then runs
 * on the page being left, and never on the one the step lands on.
 *
 * @param onStep - What to run, the same function on every render unless what it does changes.
 */
export function useHistoryStep(onStep: () => void): void {
  // A step taken while the page is on screen
  useWindowEvent('popstate', onStep)

  // A step that brings the page back
  useEffect(() => {
    // Shown while the step's event is still being handled
    if (window.event?.type === 'popstate') onStep()
  }, [onStep])
}
