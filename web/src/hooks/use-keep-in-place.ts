'use client'

import { useEffect, useLayoutEffect, useRef } from 'react'

/**
 * Where an element sat on the screen before a change, and how tall the page was, kept until the page has
 * redrawn.
 */
type HeldPlace = {
  /** The element held. */
  element: HTMLElement
  /** Its distance from the top of the window before the change, in pixels. */
  top: number
  /** The height of the page before the change, in pixels. */
  pageHeight: number
}

/**
 * How far the window can scroll when the page is only as tall as what is drawn on it, in pixels.
 *
 * @returns The furthest scroll position of the page without anything holding it taller.
 */
function furthestScrollOfContent(): number {
  // The body takes the height of its content, whatever the page around it is held at
  return document.body.getBoundingClientRect().height - window.innerHeight
}

/**
 * Keeps a pressed element where it was on the screen while what is drawn above it grows or shrinks, by
 * scrolling the window the same distance the element moved.
 *
 * A change that leaves the page shorter than where the window is scrolled to would make the browser pull the
 * window up the page, taking everything on screen with it. The page is held as tall as it was until the reader
 * scrolls to a place the shorter page reaches, and the window stays where it is.
 *
 * @returns A function to call with the element just before the change that would move it.
 */
export function useKeepInPlace(): (element: HTMLElement) => void {
  // The element to hold, between the press and the redraw
  const heldRef = useRef<HeldPlace | null>(null)

  // The way to let the page be as short as its content again, while its height is held
  const releaseHeightRef = useRef<(() => void) | null>(null)

  // After every redraw, hold the page's height, scroll back whatever distance the held element moved, then let
  // the element go
  useLayoutEffect(() => {
    // The element held, if any
    const held = heldRef.current

    // Nothing held
    if (held === null) {
      return
    }

    // Let go of an element no longer drawn, which says nothing about where it went
    if (!held.element.isConnected) {
      // The element let go
      heldRef.current = null

      // Nothing to hold
      return
    }

    // The height held by an earlier press, which this one takes over
    releaseHeightRef.current?.()

    // The page held as tall as it was, before anything reads the layout, which would pull the window up a
    // shorter page
    const root = document.documentElement
    root.style.minHeight = `${held.pageHeight}px`

    // How far the element went
    const distance = held.element.getBoundingClientRect().top - held.top

    // The window, moved by that distance at once: the page's own smooth scrolling would show the element
    // gliding back
    window.scrollBy({ top: distance, behavior: 'instant' })

    // The element let go
    heldRef.current = null

    // Where the window stands now
    const place = window.scrollY

    // A place the page reaches without being held, so there is nothing to hold it for
    if (place <= furthestScrollOfContent()) {
      // The page's height let go at once
      root.style.minHeight = ''

      // Nothing to wait for
      return
    }

    // A function which lets the page be as short as its content once the reader is back within it
    const onScroll = () => {
      // The scroll the correction above made, not the reader's own
      if (Math.abs(window.scrollY - place) < 1) {
        return
      }

      // Still past where the page ends without being held
      if (window.scrollY > furthestScrollOfContent()) {
        return
      }

      // Back within the page, so its height is let go
      releaseHeightRef.current?.()
    }

    // Watch the reader scroll
    window.addEventListener('scroll', onScroll, { passive: true })

    // The way to let the height go and stop watching
    releaseHeightRef.current = () => {
      // The reader's scrolling no longer watched
      window.removeEventListener('scroll', onScroll)

      // The page as short as its content again
      root.style.minHeight = ''

      // Nothing left to let go
      releaseHeightRef.current = null
    }
  })

  // Let the height go when the page leaves with the hook
  useEffect(() => () => releaseHeightRef.current?.(), [])

  // A function which holds an element where it stands now, and the page as tall as it stands
  const hold = (element: HTMLElement) => {
    heldRef.current = {
      element,
      top: element.getBoundingClientRect().top,
      pageHeight: document.documentElement.scrollHeight,
    }
  }

  // The way to hold an element
  return hold
}
