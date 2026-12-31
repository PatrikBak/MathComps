import { useIsomorphicEffect } from '@mantine/hooks'
import { useSearchParams } from 'next/navigation'
import { useEffect, useState } from 'react'

import { replaceQuery } from '@/components/shared/utils/url-utils'
import { useLinkArrival } from '@/hooks/use-link-arrival'
import { useArchiveQueryStore } from '@/stores/archive-query-store'

/**
 * A query going back onto a bare address.
 */
type ReturningQuery = {
  /** The bare address's own query parameters. */
  bareParams: URLSearchParams
  /** The query parameters going back onto it. */
  params: URLSearchParams
}

/**
 * The query parameters the archive goes by, which are the address's. A bare link from another page brings the reader
 * back to the ones they last had, in whichever language, and those go back on the address. A bare link pressed on the
 * archive itself leaves the archive bare.
 *
 * Hold it above a FreshOnLink, since a hook that started over with one visit takes a step back to an earlier one for a
 * link.
 *
 * @returns The query parameters.
 */
export function useArchiveQuery(): URLSearchParams {
  // The address's own query parameters
  const addressParams = useSearchParams()

  // The query the archive was last on screen with
  const lastQuery = useArchiveQueryStore((state) => state.query)

  // The query going back onto a bare address, null before any has
  const [returning, setReturning] = useState<ReturningQuery | null>(null)

  // What a bare link brings back, taken up before anything of the bare address shows
  useLinkArrival(() => {
    // A link naming something leads itself, and an archive last left bare has nothing to bring back
    if (addressParams.toString() !== '' || lastQuery === '') return

    // What the reader last had, back over this bare address
    setReturning({ bareParams: addressParams, params: new URLSearchParams(lastQuery) })
  })

  // The query parameters still on their way back, null once the address has changed
  const returningParams = returning?.bareParams === addressParams ? returning.params : null

  // Put them back on the address, as a layout effect. A plain effect takes out a filter the reader can't have, and a
  // write coming after that one would bring the filter back
  useIsomorphicEffect(() => {
    if (returningParams !== null) replaceQuery(returningParams.toString())
  }, [returningParams])

  // The query parameters the archive goes by
  const archiveParams = returningParams ?? addressParams

  // A function which notes the query the archive is on screen with
  const noteQuery = useArchiveQueryStore((state) => state.note)

  // Note it for as long as the archive is on screen
  useEffect(() => noteQuery(archiveParams.toString()), [archiveParams, noteQuery])

  // The query parameters the archive goes by
  return archiveParams
}
