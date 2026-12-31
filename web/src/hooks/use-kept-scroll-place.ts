import { useIsomorphicEffect } from '@mantine/hooks'
import { type UIEvent, type UIEventHandler, useRef } from 'react'

/**
 * Where a scroll container last stood.
 */
type ScrollPlace = {
  /** The container. */
  scroller: HTMLElement
  /** How far down it was scrolled, in pixels. */
  top: number
}

/**
 * Keeps a scroll container's place while the reader is off the page.
 *
 * Next keeps a page the reader leaves, hidden, with everything drawn on it. Going back and forth between two kept pages
 * also moves the hidden one within the document, and an element that is moved forgets how far it was scrolled. So the
 * container is put back where it stood as the page shows again, before the reader sees it. A scroll made before the
 * page runs in the browser goes unnoted.
 *
 * @returns The container's scroll handler.
 */
export function useKeptScrollPlace(): UIEventHandler<HTMLElement> {
  // Where the container last stood, null while it has never been scrolled
  const placeRef = useRef<ScrollPlace | null>(null)

  // Put the container back where it stood. Next runs every effect again when a kept page shows again, this one included
  useIsomorphicEffect(() => {
    if (placeRef.current !== null) placeRef.current.scroller.scrollTop = placeRef.current.top
  }, [])

  // A function which notes where the container stands, with every scroll
  const handleScroll = ({ currentTarget }: UIEvent<HTMLElement>) => {
    placeRef.current = { scroller: currentTarget, top: currentTarget.scrollTop }
  }

  // The container's scroll handler
  return handleScroll
}
