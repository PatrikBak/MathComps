'use client'

import { useMounted } from '@mantine/hooks'

import { useKeptScrollPlace } from '@/hooks/use-kept-scroll-place'

import { BOX_HEIGHT_PX, CONTENT_HEIGHT_PX, HARNESS_COPY } from './kept-scroll-place-harness'

/**
 * Dev-only harness for {@link useKeptScrollPlace} on its own: a box that scrolls, holding one tall block. The box is
 * drawn once the page has mounted, since no scroll before that reaches the hook.
 */
export default function KeptScrollPlacePage() {
  // Whether the page has mounted in the browser
  const isMounted = useMounted()

  // The handler noting where the box stands
  const handleScroll = useKeptScrollPlace()

  // Nothing to scroll until then
  if (!isMounted) return null

  // The box, and the block it scrolls over
  return (
    <div
      role="region"
      aria-label={HARNESS_COPY.box}
      onScroll={handleScroll}
      className="mx-auto max-w-3xl overflow-y-auto"
      style={{ height: BOX_HEIGHT_PX }}
    >
      <div style={{ height: CONTENT_HEIGHT_PX }} />
    </div>
  )
}
