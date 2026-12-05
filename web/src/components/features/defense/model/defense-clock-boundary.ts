import type { Turn } from './defense-types'

/**
 * Finds the first turn a competition entry's clock no longer covers, which is where the conversation stops
 * counting towards the entry.
 *
 * The instant itself belongs to the entry, so a turn recorded on it still counts. An unstamped draft is
 * nowhere in particular, so nothing marks it.
 *
 * @param turns - The conversation in order, oldest first.
 * @param endsAt - When the clock ran out, as an ISO-8601 string.
 *
 * @returns The id of the first turn past it, or null when none of them is.
 */
export function findFirstUncountedTurnId(turns: readonly Turn[], endsAt: string): string | null {
  // The instant the entry stops covering what is said
  const endsAtMs = Date.parse(endsAt)

  // Read in order, so the first one past it is the earliest one past it
  for (const turn of turns) {
    // A turn nothing has stamped or named cannot be pointed at
    if (turn.createdAt === null || turn.id === null) {
      continue
    }

    // The first one past the instant is the one the line sits above
    if (Date.parse(turn.createdAt) > endsAtMs) {
      return turn.id
    }
  }

  // Everything said so far is covered
  return null
}
