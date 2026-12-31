import { useCallback, useState } from 'react'

import {
  mergeOwnedParams,
  paramAddress,
  pushQuery,
  replaceQuery,
} from '@/components/shared/utils/url-utils'
import { useHistoryStep } from '@/hooks/use-history-step'
import { useInitialUrlState } from '@/hooks/use-initial-url-state'

import { URL_PARAMS } from '../utils/search-url-serialization'

/**
 * Where the URL says whether the competition browser is open.
 */
const BROWSER_ADDRESS = paramAddress(URL_PARAMS.BROWSE_COMPETITIONS)

/**
 * What the URL's parameter holds while the competition browser is open.
 */
const OPEN_VALUE = 'true'

/**
 * Return type of the {@link useCompetitionBrowserModal} hook
 */
type UseCompetitionBrowserModalReturn = {
  /** Whether the competition browser modal is currently open */
  isOpen: boolean
  /** Opens the competition browser modal and updates the URL */
  open: () => void
  /** Closes the competition browser modal and removes the url param indicating the modal is open */
  closeWithUrlUpdate: () => void
  /** Closes the modal UI state without updating the URL (useful when something else will update the URL) */
  closeWithoutUrlUpdate: () => void
}

/**
 * Hook for managing the competition browser modal's open/close state.
 *
 * Uses internal React state for the modal visibility, with URL synchronization:
 * - Reads the URL once, on the first render, so a direct link lands with the modal already open
 * - Writes to URL when opening/closing (for shareable links)
 * - Follows browser history, where opening adds a step, so Back closes the modal
 *
 * Internal state (not URL-derived per render) keeps the modal isolated from debounced filter URL
 * updates, so those can't race with the modal's own open/close writes.
 */
export function useCompetitionBrowserModal(): UseCompetitionBrowserModalReturn {
  // Whether the link the page was opened on asked for the browser
  const wasAskedFor = useInitialUrlState(asksForBrowser)

  // Internal state for modal visibility
  const [isOpen, setIsOpen] = useState(wasAskedFor)

  // A function which shows the browser only where a step through history lands on a URL asking for it
  const followHistory = useCallback(
    () => setIsOpen(asksForBrowser(new URLSearchParams(window.location.search))),
    []
  )

  // The browser following every step back or forward
  useHistoryStep(followHistory)

  /** Opens the competition browser modal and updates the URL */
  const open = useCallback(() => {
    // Update internal state first (immediate UI response)
    setIsOpen(true)

    // Then update URL for shareability
    pushQuery(mergeOwnedParams(BROWSER_ADDRESS.toQuery(OPEN_VALUE), BROWSER_ADDRESS.params))
  }, [])

  /** Closes the competition browser modal and removes the browse competitions param from URL */
  const closeWithUrlUpdate = useCallback(() => {
    // Update internal state first (immediate UI response)
    setIsOpen(false)

    // Then update URL, in place of the step that opened the modal, so Back never opens it again
    replaceQuery(mergeOwnedParams(BROWSER_ADDRESS.toQuery(null), BROWSER_ADDRESS.params))
  }, [])

  /**
   * Closes the modal UI state only, without updating the URL.
   * Used when the caller will update the URL themselves, since a write here would throw their navigation away
   */
  const closeWithoutUrlUpdate = useCallback(() => {
    setIsOpen(false)
  }, [])

  // Return the state and actions for the parent component to use
  return { isOpen, open, closeWithUrlUpdate, closeWithoutUrlUpdate }
}

/**
 * Tells whether a URL asks for the competition browser to be open.
 *
 * @param params - The URL's query parameters.
 *
 * @returns Whether it does.
 */
function asksForBrowser(params: URLSearchParams): boolean {
  // Named in the query
  return BROWSER_ADDRESS.read(params) === OPEN_VALUE
}
