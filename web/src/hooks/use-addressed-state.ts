'use client'

import { type Dispatch, type SetStateAction, useCallback, useState } from 'react'

import type { AddressedValue } from '@/components/shared/utils/url-utils'
import { useAddressSync } from '@/hooks/use-address-sync'
import { useHistoryStep } from '@/hooks/use-history-step'
import { useInitialUrlState } from '@/hooks/use-initial-url-state'
import { useLinkArrival } from '@/hooks/use-link-arrival'

/**
 * Options for {@link useAddressedState}.
 *
 * @template TValue - The value.
 */
export type UseAddressedStateOptions<TValue> = {
  /** Where the value sits on the address, the same object on every render. */
  address: AddressedValue<TValue>
  /** The value the address carries for the value held; the value held itself when left out. */
  carried?: (held: TValue) => TValue
  /**
   * The value held after a step back or forward through history, from the value that step's address names and the
   * value held before it; the value the step names when left out.
   */
  followHistory?: (named: TValue, held: TValue) => TValue
}

/**
 * A value kept in the address, so a reload or a link opens on it too. It starts at what the address says as the hook
 * first runs, and {@link useAddressSync} keeps the address saying it, every other query parameter left as it stands.
 * A step back or forward through history takes it to what that step's address names, or to what
 * {@link UseAddressedStateOptions.followHistory} makes of that.
 *
 * A link bringing the reader back to the page takes it to what the link's address names. One naming none of the value's
 * parameters leaves the value as it was, and the value goes back on the address.
 *
 * The address sync takes the first query it gets as what the address already says, and starting at the address is
 * what makes that true. A value set during the first render, from data that render already holds, still reaches the
 * address. A carried value that differs from the value held on the first render is taken as already on the address,
 * until the carried value changes.
 *
 * Hold it above any Activity the page itself can hide. A hidden one stops listening for history, so a step taken while
 * it is hidden goes unfollowed.
 *
 * @template TValue - The value.
 *
 * @param options - Where the value sits on the address, and how it follows history.
 *
 * @returns The value held and its setter, the way {@link useState} hands them back.
 */
export function useAddressedState<TValue>({
  address,
  carried,
  followHistory,
}: UseAddressedStateOptions<TValue>): [TValue, Dispatch<SetStateAction<TValue>>] {
  // The value the address named when the hook first ran
  const addressed = useInitialUrlState(address.read)

  // The value held, the address's at first
  const [held, setHeld] = useState(addressed)

  // The value a link bringing the reader back names, held from then on
  useLinkArrival((searchParams) => {
    // Only a link naming the value has a say in it
    if (address.params.some((param) => searchParams.has(param))) setHeld(address.read(searchParams))
  })

  // The value held as the address carries it
  const query = address.toQuery(carried === undefined ? held : carried(held))

  // The address kept saying it, every other parameter left as it stands
  useAddressSync(query, address.params)

  // A function which brings the value held in line with a step back or forward through history
  const followAddress = useCallback(() => {
    // The value the step's address names
    const named = address.read(new URLSearchParams(window.location.search))

    // The value held after the step
    setHeld((previous) => (followHistory === undefined ? named : followHistory(named, previous)))
  }, [address, followHistory])

  // The value held following every step back or forward through history
  useHistoryStep(followAddress)

  // The value held, and its setter
  return [held, setHeld]
}
