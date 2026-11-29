'use client'

import { useWindowEvent } from '@mantine/hooks'
import { useCallback, useMemo, useState } from 'react'

import { useAddressSync } from '@/hooks/use-address-sync'
import { useInitialUrlState } from '@/hooks/use-initial-url-state'

import { OPEN_POOL_FILTER, type PoolFilter, withListedTargets } from '../model/pool-filter'
import {
  fromPoolFilterQuery,
  POOL_FILTER_PARAMS,
  toPoolFilterQuery,
} from '../model/pool-filter-url'
import { recommendationTargetsOf } from '../model/recommendation-targets'
import type { SelectionIndex } from '../model/selection-state'

/**
 * Return type for {@link usePoolFilters}.
 */
export type UsePoolFiltersResult = {
  /** What the pool is narrowed to. */
  filter: PoolFilter
  /** Replaces one field of the filter. */
  setField: <TField extends keyof PoolFilter>(field: TField, value: PoolFilter[TField]) => void
  /** Opens every filter back up. */
  clearAll: () => void
}

/**
 * Holds what the pool is narrowed to, one filter across every layout of the pool. The filter is carried in the
 * address beside the problem open over the pool, so a reload or a shared link comes back to the same pool. A step back
 * or forward through history takes the pool to the filter that step's address holds, while the pool is hidden behind
 * a problem as well. Once the selection arrives, a pick no problem can be recommended for narrows nothing and leaves
 * the address, a paper whose board has been finalized among them.
 *
 * @param selection - The selection's categories and boards; null until its read lands.
 *
 * @returns The filter, and the ways to change it.
 */
export function usePoolFilters(
  selection: Pick<SelectionIndex, 'categories' | 'boards'> | null
): UsePoolFiltersResult {
  // What the address narrowed the pool to when the page opened
  const addressedFilter = useInitialUrlState(fromPoolFilterQuery)

  // What the pool is narrowed to as picked, the address's filter at first, whatever targets it names
  const [picked, setPicked] = useState<PoolFilter>(addressedFilter)

  // What the pool is narrowed to: the filter as picked, once the selection arrives with only the picks a problem can
  // be recommended for
  const filter = useMemo(
    () =>
      selection === null
        ? picked
        : withListedTargets(
            picked,
            recommendationTargetsOf(selection.categories, selection.boards)
          ),
    [picked, selection]
  )

  // The address carrying the filter, every other parameter left as it stands
  useAddressSync(toPoolFilterQuery(filter), POOL_FILTER_PARAMS)

  // A function which takes the pool to the filter the address holds
  const followAddress = useCallback(
    () => setPicked(fromPoolFilterQuery(new URLSearchParams(window.location.search))),
    []
  )

  // The address's filter after every step back or forward through history
  useWindowEvent('popstate', followAddress)

  // A function which replaces one field, against whatever the filter is when the change lands
  const setField = useCallback(
    <TField extends keyof PoolFilter>(field: TField, value: PoolFilter[TField]) =>
      setPicked((previous) => ({ ...previous, [field]: value })),
    []
  )

  // A function which opens every filter back up
  const clearAll = useCallback(() => setPicked(OPEN_POOL_FILTER), [])

  // The filter and the ways to change it, held steady while the filter stands
  return useMemo(() => ({ filter, setField, clearAll }), [filter, setField, clearAll])
}
