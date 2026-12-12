'use client'

import { useCallback, useRef } from 'react'

import { focusForReader } from '@/components/shared/utils/focus-utils'

/**
 * Return type for {@link useFocusAfterPress}.
 */
export type UseFocusAfterPressResult = {
  /** Notes a press, so the next control given {@link UseFocusAfterPressResult.focusRef} to appear takes the focus. */
  notePress: () => void
  /** The ref of a control that takes the focus as it appears, once a press was noted. */
  focusRef: (control: HTMLElement | null) => void
}

/**
 * Hands the focus to the first control appearing after a press, such as the one taking the pressed control's place,
 * so the focus never drops to the page as the pressed control goes. A control appearing with no press before it
 * leaves the focus where it is.
 *
 * @returns The way to note a press, and the ref of the controls that can take the focus after one.
 */
export function useFocusAfterPress(): UseFocusAfterPressResult {
  // Whether a press was noted and no control has taken the focus since
  const isPressPendingRef = useRef(false)

  // A function which notes a press
  const notePress = useCallback(() => {
    // The next control to appear takes the focus
    isPressPendingRef.current = true
  }, [])

  // A function which hands the focus to a control as it appears, after a press
  const focusRef = useCallback((control: HTMLElement | null) => {
    // No press waiting, or the control going away
    if (control === null || !isPressPendingRef.current) return

    // The press is answered
    isPressPendingRef.current = false

    // Focused in place, ringed only after a key
    focusForReader(control, { preventScroll: true })
  }, [])

  // The way to note a press, and the ref taking the focus after one
  return { notePress, focusRef }
}
