'use client'

import { useCallback, useMemo } from 'react'

import { paramAddress } from '@/components/shared/utils/url-utils'

import { useAddressedState } from './use-addressed-state'

/**
 * What {@link useAddressedDisclosure} hands back.
 */
export type AddressedDisclosure = {
  /** Which of the things the query parameter names is open, or null while none is. */
  openedValue: string | null
  /** Opens the thing a value names, and puts that value on the address. */
  open: (value: string) => void
  /** Closes whatever is open, and takes its value back off the address. */
  close: () => void
}

/**
 * One open thing among many, named by a query parameter, so that the address bar is a link to what is on
 * screen and sending that link opens it again.
 *
 * Hold it above every thing that shares the parameter rather than inside each of them: one opening has to
 * close the last, and per-thing copies of the same parameter would each keep their own answer.
 *
 * {@link useAddressedState} keeps the address. An opening replaces it in place, and a navigation that drops the
 * parameter leaves the thing open and puts the parameter back. A step back or forward through history opens
 * what that step's address names, and closes the open thing when the address names none.
 *
 * @param param - The query parameter that names the open thing.
 *
 * @returns What is open, and the two ways to change it.
 */
export function useAddressedDisclosure(param: string): AddressedDisclosure {
  // The open thing's place on the address, in the one query parameter it owns
  const address = useMemo(() => paramAddress(param), [param])

  // What is open now, at first what the address asked for when the page opened
  const [openedValue, setOpenedValue] = useAddressedState({ address })

  // A function which opens the thing a value names
  const open = useCallback((value: string) => setOpenedValue(value), [setOpenedValue])

  // A function which closes whatever is open
  const close = useCallback(() => setOpenedValue(null), [setOpenedValue])

  // What is open, and the two ways to change it
  return { openedValue, open, close }
}
