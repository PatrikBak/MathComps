'use client'

import { clamp, useWindowScroll } from '@mantine/hooks'

/**
 * A hook returning how much of the page the reader has scrolled through, from 0 at the top to 1 at the bottom.
 *
 * @returns The share of the page scrolled through, 0 before hydration and on a page too short to scroll.
 */
export function usePageScrollProgress(): number {
  // How far the page is scrolled
  const [scroll] = useWindowScroll()

  // How far the page can scroll at all, nothing on the server
  const scrollRange =
    typeof document === 'undefined'
      ? 0
      : document.documentElement.scrollHeight - document.documentElement.clientHeight

  // A page too short to scroll shows no progress
  if (scrollRange <= 0) {
    return 0
  }

  // The share scrolled, kept between 0 and 1 while an overscroll bounce runs past either end
  return clamp(scroll.y / scrollRange, 0, 1)
}
