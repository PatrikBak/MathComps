/** The lowest score a rating gives an aspect, on every scale. */
export const MIN_SCORE = 1

/** How many steps of a scale make up one whole score: scores fall on tenths. */
export const STEPS_PER_POINT = 10

/** How far apart two neighbouring scores a press on a bar gives are: half a score. */
export const BAR_STEP = 0.5

/**
 * Every whole score on a scale, lowest first.
 *
 * @param top - The scale's highest score.
 *
 * @returns The whole scores from the lowest to the top.
 */
export function wholeScores(top: number): number[] {
  // One score per whole step from the lowest up to the top
  return Array.from({ length: top - MIN_SCORE + 1 }, (_slot, offset) => MIN_SCORE + offset)
}

/**
 * Moves a score along a scale, never past either end. No score moved up lands on the lowest, and moved down stays
 * none.
 *
 * @param score - The score; null for none.
 * @param steps - How many tenths to move it, up for positive and down for negative.
 * @param top - The scale's highest score.
 *
 * @returns The score moved to; null for none.
 */
export function stepScore(score: number | null, steps: number, top: number): number | null {
  // No score, which only a move up turns into one
  if (score === null) return steps > 0 ? MIN_SCORE : null

  // The score counted in whole steps, so adding tenths never drifts off one
  const moved = Math.round(score * STEPS_PER_POINT) + steps

  // Kept on the scale
  const kept = Math.min(Math.max(moved, MIN_SCORE * STEPS_PER_POINT), top * STEPS_PER_POINT)

  // Back in whole scores
  return kept / STEPS_PER_POINT
}

/**
 * What a key does to a score: the score it moves to, null where it takes the score back.
 *
 * @param score - The score before the key; null for none.
 * @param isShifted - Whether Shift was held with the key.
 * @param top - The scale's highest score.
 *
 * @returns The score after it; null for none.
 */
type ScoreKey = (score: number | null, isShifted: boolean, top: number) => number | null

/** How many steps of the scale a large move takes a score, Shift with an arrow or a Page key: a bar's step. */
const LARGE_STEPS = BAR_STEP * STEPS_PER_POINT

/**
 * What each key a score's slider answers does to the score. Left and right move it a tenth, or half a score with
 * Shift. Page Up and Page Down move it half a score, Home and End jump to the scale's ends, and Backspace and Delete
 * take it back.
 */
export const SCORE_KEYS: Readonly<Record<string, ScoreKey | undefined>> = {
  ArrowRight: (score, isShifted, top) => stepScore(score, isShifted ? LARGE_STEPS : 1, top),
  ArrowLeft: (score, isShifted, top) => stepScore(score, isShifted ? -LARGE_STEPS : -1, top),
  PageUp: (score, _isShifted, top) => stepScore(score, LARGE_STEPS, top),
  PageDown: (score, _isShifted, top) => stepScore(score, -LARGE_STEPS, top),
  Home: () => MIN_SCORE,
  End: (_score, _isShifted, top) => top,
  Backspace: () => null,
  Delete: () => null,
}

/**
 * The score a press lands on along a bar that runs from no score at its left edge to the scale's top at its right:
 * the bar's step whose stretch holds the press, never below the lowest score.
 *
 * @param fraction - How far along the bar the press is, from 0 at its left edge to 1 at its right.
 * @param top - The scale's highest score.
 *
 * @returns The score.
 */
export function scoreAt(fraction: number, top: number): number {
  // The bar's steps from its left edge to the end of the one pressed
  const steps = Math.ceil((fraction * top) / BAR_STEP)

  // That step's score, kept on the scale
  return Math.min(Math.max(steps * BAR_STEP, MIN_SCORE), top)
}
