'use client'

import type { ReadonlyURLSearchParams } from 'next/navigation'
import { useRouter, useSearchParams } from 'next/navigation'
import { useEffect, useState } from 'react'

import { useWayBackStore } from '@/stores/way-back-store'

/**
 * Runs a callback each time a link from another page brings the reader back to the page, even one followed before.
 *
 * Next keeps a page the reader leaves, with all its state, so a link back finds the page as it was left, and this is
 * where the page takes up what the link names. The page's first opening doesn't count, and neither does a step back or
 * forward through history, a link to the page already on screen, or the site itself sending the reader back.
 *
 * A reload makes Next forget the visits before it, and so does signing in or out. A step onto a forgotten visit counts
 * as a link.
 *
 * @param onArrival - What to run, with the query parameters of the link's address. It runs while the page renders,
 * before anything of the old visit shows or writes to the address, so all it may do is set the caller's own state.
 */
export function useLinkArrival(onArrival: (searchParams: ReadonlyURLSearchParams) => void): void {
  // Next's id of the visit the page is on. A link leading here from another page brings a new one, and a step through
  // history brings back the id of the visit it lands on
  const { bfcacheId } = useRouter()

  // The query parameters of the address
  const searchParams = useSearchParams()

  // The query of the address the site is sending the reader back to, null while it is sending them nowhere
  const wayBackQuery = useWayBackStore((state) => state.query)

  // The visits so far, by their ids
  const [visitIds, setVisitIds] = useState<readonly string[]>([bfcacheId])

  // A visit that has just started
  if (!visitIds.includes(bfcacheId)) {
    // Known from now on
    setVisitIds([...visitIds, bfcacheId])

    // A link's visit, taken up by the caller, unless this is where the site is sending the reader back to
    if (searchParams.toString() !== wayBackQuery) onArrival(searchParams)
  }

  // A function which forgets the address the site was sending the reader back to
  const endWayBack = useWayBackStore((state) => state.end)

  // The way back ends once the page is on screen
  useEffect(endWayBack, [bfcacheId, endWayBack])
}
