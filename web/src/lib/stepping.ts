/**
 * Where the open item sits in the list being walked.
 */
export type SelectionPosition = {
  /** The open item's 1-based place among the listed items. */
  index: number
  /** How many items are listed. */
  total: number
}

/**
 * Finds where the open item sits in the list.
 *
 * @param orderedIds - Every listed item's id, in the order the list shows them.
 * @param openId - The item open, or null while none is.
 *
 * @returns The open item's 0-based index, or -1 when none is open and when the one that is sits outside the list.
 */
function resolveOpenIndex(orderedIds: readonly string[], openId: string | null): number {
  // Nothing open sits before the list rather than anywhere in it
  if (openId === null) return -1

  // Where the list holds it, which is -1 for an item the list doesn't hold
  return orderedIds.indexOf(openId)
}

/**
 * Says whether the walk passes over an item without stopping on it.
 */
export type IsSkipped = (id: string) => boolean

/** A walk that stops on every item. */
const SKIPS_NOTHING: IsSkipped = () => false

/**
 * Finds the nearest item along the list that the walk stops on.
 *
 * With nothing open the list can only be stepped into, never back out of: entering it is a move forward onto the
 * first item the walk stops on, and there is nothing behind that. One open but outside the list has no place to step
 * from, and stepping into the list from it would be a move nobody asked for.
 *
 * @param orderedIds - Every listed item's id, in the order the list shows them.
 * @param openId - The item open, or null while none is.
 * @param delta - Which way to move: forward or back.
 * @param isSkipped - Which items the walk passes over.
 *
 * @returns The item to move to, or null when there is none to move to.
 */
export function stepTarget(
  orderedIds: readonly string[],
  openId: string | null,
  delta: 1 | -1,
  isSkipped: IsSkipped = SKIPS_NOTHING
): string | null {
  // Where the walk starts from, -1 with nothing open
  const openIndex = resolveOpenIndex(orderedIds, openId)

  // Open outside the list, so there is no place to walk from
  if (openId !== null && openIndex < 0) return null

  // One item along at a time, for as long as the list goes on
  for (let index = openIndex + delta; index >= 0 && index < orderedIds.length; index += delta) {
    // The first item the walk stops on
    if (!isSkipped(orderedIds[index])) return orderedIds[index]
  }

  // Nothing left to stop on, so the list stays where it is
  return null
}

/**
 * Counts where the open item sits in the list.
 *
 * @param orderedIds - Every listed item's id, in the order the list shows them.
 * @param openId - The item open, or null while none is.
 *
 * @returns Its place, or null when nothing is open and when the one that is sits outside the list.
 */
export function describePosition(
  orderedIds: readonly string[],
  openId: string | null
): SelectionPosition | null {
  // Where the open item sits
  const openIndex = resolveOpenIndex(orderedIds, openId)

  // An item the list doesn't hold has no place in it to report
  if (openIndex < 0) return null

  // Its place, counted the way it reads rather than the way it is indexed
  return { index: openIndex + 1, total: orderedIds.length }
}
