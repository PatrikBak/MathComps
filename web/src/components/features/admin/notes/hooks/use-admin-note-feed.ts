import { useLocale } from 'next-intl'
import { useCallback, useMemo, useState } from 'react'

import type { ApiCaller } from '@/hooks/use-api'
import { usePagedQuery } from '@/hooks/use-paged-query'
import { dedupePagedItems } from '@/lib/api/paged-list'
import { cachePolicy } from '@/lib/query-config'
import type { QueryUiState } from '@/lib/query-ui-state'

import type { AdminNoteFeedItem } from '../model/note-types'
import { fetchAdminNoteFeed } from '../services/note-service'
import { noteFeedQueryKey } from './note-cache'

/**
 * What {@link useAdminNoteFeed} hands back.
 */
type UseAdminNoteFeedResult = {
  /** Every note loaded so far, newest first. */
  items: AdminNoteFeedItem[]
  /** How many notes the narrowing leaves in all. */
  totalCount: number
  /** Whether more pages remain. */
  hasMore: boolean
  /** Whether another page is on its way. */
  isLoadingMore: boolean
  /** Whether only the open notes are shown, leaving out the settled ones and praise. */
  openOnly: boolean
  /** Shows only the open notes, or every note again. */
  setOpenOnly: (openOnly: boolean) => void
  /** Loads the next page, keeping the ones already read. */
  loadMore: () => void
  /** The state of the fetch. */
  uiState: QueryUiState
}

/**
 * Reads notes across every conversation, which is what makes what has been concluded readable without opening
 * the conversations it was concluded in.
 *
 * Pages accumulate rather than replace: the feed is scanned back through, and swapping a page out from under a
 * reader who asked for more would take away the ones they were reading.
 *
 * @param enabled - Whether the feed is on screen and so worth reading.
 * @returns The feed as described by {@link UseAdminNoteFeedResult}.
 */
export function useAdminNoteFeed(enabled: boolean): UseAdminNoteFeedResult {
  // The language the feed is read in
  const locale = useLocale()

  // Whether only the open notes are shown
  const [openOnly, setOpenOnly] = useState(false)

  // Fetches one page of notes
  const fetchPage = useCallback(
    (apiCall: ApiCaller, pageNumber: number) => fetchAdminNoteFeed(apiCall, openOnly, pageNumber),
    [openOnly]
  )

  // The feed itself, a page of notes at a time
  const paged = usePagedQuery({
    queryKey: noteFeedQueryKey(openOnly, locale),
    fetchPage,
    // The feed is an admin's own read, so it is made as them
    requireAuth: true,
    enabled,
    // Read again when the feed opens gone stale, and held still while an admin reads back through it
    cachePolicy: cachePolicy.onDemand,
  })

  // The pages read so far, which stay put across renders where the result object doesn't
  const { pages } = paged

  // Every loaded page flattened into one list
  const items = useMemo(() => dedupePagedItems(pages, (item) => item.note.id), [pages])

  // The notes read so far, and the ways to read further
  return {
    items,
    totalCount: paged.totalCount,
    hasMore: paged.hasMore,
    isLoadingMore: paged.isLoadingMore,
    openOnly,
    setOpenOnly,
    loadMore: paged.loadMore,
    uiState: paged.uiState,
  }
}
