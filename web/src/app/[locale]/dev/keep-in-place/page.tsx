'use client'

import { useMounted } from '@mantine/hooks'
import type { MouseEvent } from 'react'
import { useState } from 'react'

import { useKeepInPlace } from '@/hooks/use-keep-in-place'

import {
  ABOVE_HEIGHT_PX,
  GROWTH_PX,
  HARNESS_COPY,
  MIDDLE_HEIGHT_PX,
  TAIL_HEIGHT_PX,
} from './keep-in-place-harness'

/**
 * Dev-only harness for {@link useKeepInPlace} on its own: a block that grows above a button in the press that
 * holds the button, and a tail at the end of the page that folds in the press that holds the button above it.
 * The browser's own scroll anchoring is off, since it would move the window before the hook did.
 */
export default function KeepInPlacePage() {
  // Whether the page has mounted in the browser
  const isMounted = useMounted()

  // A function which holds an element where it stands, before a change that would move it
  const keepInPlace = useKeepInPlace()

  // Whether the block above the buttons has grown
  const [isGrown, setIsGrown] = useState(false)

  // Whether the tail at the end of the page is open
  const [isTailOpen, setIsTailOpen] = useState(true)

  // A function which grows or shrinks the block above, holding the button pressed
  const toggleGrown = (event: MouseEvent<HTMLButtonElement>) => {
    // The button, held where it stands
    keepInPlace(event.currentTarget)

    // The block above, taller or shorter
    setIsGrown((grown) => !grown)
  }

  // A function which folds or opens the tail, holding the button pressed
  const toggleTail = (event: MouseEvent<HTMLButtonElement>) => {
    // The button, held where it stands
    keepInPlace(event.currentTarget)

    // The tail, folded or open
    setIsTailOpen((open) => !open)
  }

  // Nothing before the page has mounted, so a press only lands once the buttons work
  if (!isMounted) return null

  // The block above, the button growing it, the stretch between, then the tail with its own button
  return (
    <div className="mx-auto max-w-3xl px-4 py-8">
      {/* Scroll anchoring off */}
      <style>{'html { overflow-anchor: none; }'}</style>

      {/* Block above */}
      <section
        aria-label={HARNESS_COPY.above}
        style={{ height: ABOVE_HEIGHT_PX + (isGrown ? GROWTH_PX : 0) }}
        className="rounded-sm bg-wash"
      />

      {/* Grow button */}
      <button
        type="button"
        onClick={toggleGrown}
        className="my-2 h-10 rounded-sm bg-wash-strong px-3"
      >
        {HARNESS_COPY.grow}
      </button>

      {/* Stretch between */}
      <div style={{ height: MIDDLE_HEIGHT_PX }} className="rounded-sm bg-wash" />

      {/* Tail */}
      <section aria-label={HARNESS_COPY.tail}>
        <button
          type="button"
          onClick={toggleTail}
          className="my-2 h-10 rounded-sm bg-wash-strong px-3"
        >
          {HARNESS_COPY.fold}
        </button>
        {isTailOpen && <div style={{ height: TAIL_HEIGHT_PX }} className="rounded-sm bg-wash" />}
      </section>
    </div>
  )
}
