'use client'

import { useCallback, useMemo } from 'react'

import { useAddressedState } from '@/hooks/use-addressed-state'

import { OPEN_POOL_FILTER, type PoolFilter, withListedTargets } from '../model/pool-filter'
import { POOL_FILTER_ADDRESS } from '../model/pool-filter-url'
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
 * the address, a paper whose board has been finalized among them. A selection already read as the pool opens leaves
 * such a pick on the address until the filter next changes.
 *
 * @param selection - The selection's categories and boards; null until its read lands.
 *
 * @returns The filter, and the ways to change it.
 */
export function usePoolFilters(
  selection: Pick<SelectionIndex, 'categories' | 'boards'> | null
): UsePoolFiltersResult {
  // A function which narrows a filter to the picks a problem can be recommended for, once the selection has arrived
  const narrowed = useCallback(
    (picked: PoolFilter) =>
      selection === null
        ? picked
        : withListedTargets(
            picked,
            recommendationTargetsOf(selection.categories, selection.boards)
          ),
    [selection]
  )

  // What the pool is narrowed to as picked, at first the address's filter whatever targets it names; the address
  // carries it narrowed
  const [picked, setPicked] = useAddressedState({
    address: POOL_FILTER_ADDRESS,
    carried: narrowed,
  })

  // What the pool is narrowed to: the filter as picked, keeping only the picks a problem can be recommended for
  const filter = useMemo(() => narrowed(picked), [narrowed, picked])

  // A function which replaces one field, against whatever the filter is when the change lands
  const setField = useCallback(
    <TField extends keyof PoolFilter>(field: TField, value: PoolFilter[TField]) =>
      setPicked((previous) => ({ ...previous, [field]: value })),
    [setPicked]
  )

  // A function which opens every filter back up
  const clearAll = useCallback(() => setPicked(OPEN_POOL_FILTER), [setPicked])

  // The filter and the ways to change it, held steady while the filter stands
  return useMemo(() => ({ filter, setField, clearAll }), [filter, setField, clearAll])
}
