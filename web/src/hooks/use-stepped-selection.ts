import { useCallback, useState } from 'react'

import {
  describePosition,
  type IsSkipped,
  type SelectionPosition,
  stepTarget,
} from '@/lib/stepping'

/**
 * What {@link useSteppedSelection} hands back.
 */
export type UseSteppedSelectionResult = {
  /** The item open; null while none is. */
  openId: string | null
  /** Where the open item sits in the list; null while none is open or it sits outside the list. */
  position: SelectionPosition | null
  /** Opens one item. */
  open: (id: string) => void
  /** Closes whichever is open. */
  close: () => void
  /** Moves forward or back to the nearest item a step stops on, staying put where there is none. */
  step: (delta: 1 | -1) => void
  /** Whether there is an item forward or back for a step to stop on. */
  canStep: (delta: 1 | -1) => boolean
}

/**
 * What {@link useSteppedSelection} walks.
 */
type UseSteppedSelectionOptions = {
  /** Every listed item's id, in the order the list shows them. */
  orderedIds: string[]
  /** The item open when the list is first shown; null for none. */
  initialOpenId: string | null
  /** Which items a step passes over, though they can still be opened; absent where a step stops on every one. */
  isSkipped?: IsSkipped
}

/**
 * Holds which item of a list is open, and walks the list from it.
 *
 * Where each move lands is worked out in {@link stepTarget}, and the open item's place in {@link describePosition}.
 *
 * @param options - The list, the item open at first, and which items a step passes over.
 *
 * @returns The selection as described by {@link UseSteppedSelectionResult}.
 */
export function useSteppedSelection({
  orderedIds,
  initialOpenId,
  isSkipped,
}: UseSteppedSelectionOptions): UseSteppedSelectionResult {
  // Which item is open
  const [openId, setOpenId] = useState<string | null>(initialOpenId)

  // A function which tells whether there is somewhere to step to
  const canStep = useCallback(
    (delta: 1 | -1) => stepTarget(orderedIds, openId, delta, isSkipped) !== null,
    [orderedIds, openId, isSkipped]
  )

  // A function which moves along the list, staying put where the walk has run out
  const step = useCallback(
    (delta: 1 | -1) => {
      // Where the move lands
      const target = stepTarget(orderedIds, openId, delta, isSkipped)

      // Move there, unless the walk has run out
      if (target !== null) setOpenId(target)
    },
    [orderedIds, openId, isSkipped]
  )

  // A function which opens one item
  const open = useCallback((id: string) => setOpenId(id), [])

  // A function which closes whichever item is open
  const close = useCallback(() => setOpenId(null), [])

  // Where the open item sits in the list
  const position = describePosition(orderedIds, openId)

  // Which item is open, where it sits, and every way of moving off it
  return { openId, position, open, close, step, canStep }
}
