import type {
  DifficultyScore,
  RatingScores,
  SelectionData,
} from '@/components/features/problem-selection/model/selection-types'
import { isDecimal } from '@/components/shared/utils/number-utils'

import { readFields, refuseWith, SELECTION_CATEGORIES } from './selection-writes'

/**
 * How the organization's reviewers rate, which the backend holds a rating's scores to: the beauty's top, whether a
 * difficulty is rated per category, and the difficulty's top.
 */
export type RatingScales = Pick<
  SelectionData,
  'beautyTop' | 'ratesDifficultyPerCategory' | 'difficultyTop'
>

/** The lowest score on every one of the backend's rating scales. */
const MIN_SCORE = 1

/** How many steps of the backend's rating scales make up one whole score. */
const STEPS_PER_POINT = 10

/**
 * Reads a number a rating sends as the backend binds it: one {@link isDecimal} accepts, or null for none. Anything
 * else is refused as a malformed body, a field left out included.
 *
 * @param sent - The value sent; undefined where the field was left out.
 *
 * @returns The number, or null where null was sent.
 */
function readNumber(sent: unknown): number | null {
  // None given
  if (sent === null) return null

  // Anything but a number the backend binds as a decimal
  if (!isDecimal(sent)) refuseWith('MalformedRequest')

  // The number
  return Number(sent)
}

/**
 * Holds a number to a scale, refusing one the scale doesn't hold. The scale's scores are built here rather than
 * taken from the app's, so the fake refuses what the backend refuses whatever the app's scale offers.
 *
 * @param number - The number.
 * @param top - The scale's highest score.
 *
 * @returns The score.
 */
function scoreOnScale(number: number, top: number): number {
  // Every score the scale holds, lowest first, each built from whole steps so none drifts off its tenth
  const scores = Array.from(
    { length: (top - MIN_SCORE) * STEPS_PER_POINT + 1 },
    (_slot, step) => (MIN_SCORE * STEPS_PER_POINT + step) / STEPS_PER_POINT
  )

  // The number's score on the scale
  const score = scores.find((candidate) => candidate === number)

  // A number off the scale
  if (score === undefined) refuseWith('ProposalRatingValue')

  // The score
  return score
}

/**
 * Reads the difficulties a rating sends as the backend binds them: a list of scores, each naming its scale's category
 * or null for none, and each giving a number. Anything else is refused as a malformed body, a field left out included.
 *
 * @param sent - The value sent; undefined where the field was left out.
 *
 * @returns Each difficulty sent, in the order it was sent, its number not yet held to a scale.
 */
function readDifficulties(sent: unknown): DifficultyScore[] {
  // Anything but a list, which the backend cannot bind
  if (!Array.isArray(sent)) refuseWith('MalformedRequest')

  // Each difficulty bound
  return sent.map((item: unknown) => {
    // Anything but an object, which the backend cannot bind
    if (typeof item !== 'object' || item === null) refuseWith('MalformedRequest')

    // The category and the score sent
    const { category, score } = item as Record<string, unknown>

    // A category that is neither a name nor null, which the backend cannot bind
    if (category !== null && typeof category !== 'string') refuseWith('MalformedRequest')

    // The score, which the backend binds only as a number
    const number = readNumber(score)

    // A difficulty with no score, which the backend cannot bind
    if (number === null) refuseWith('MalformedRequest')

    // The difficulty
    return { category, score: number }
  })
}

/**
 * Reads the scores a rating gives, as the backend binds and checks them: the beauty against its top, and each
 * difficulty against the scale of its category, the difficulties coming back in the order the scales run. A null
 * beauty is one not given, and a scale missing from the difficulties is one not scored.
 *
 * @param body - The body as it went out; null when there was none.
 * @param scales - The scales the organization rates on.
 *
 * @returns The scores.
 */
export function readScores(
  body: string | null,
  { beautyTop, ratesDifficultyPerCategory, difficultyTop }: RatingScales
): RatingScores {
  // The fields sent
  const fields = readFields(body)

  // The beauty, bound before any score meets a scale, as the backend binds the whole body first
  const beauty = readNumber(fields.beauty)

  // The difficulties, bound before any score meets a scale too
  const difficulties = readDifficulties(fields.difficulties)

  // The beauty, held to its top
  const beautyScore = beauty === null ? null : scoreOnScale(beauty, beautyTop)

  // The category of each difficulty scale, in the order the scales run: one per category, or one naming none
  const scaleCategories: (string | null)[] = ratesDifficultyPerCategory
    ? SELECTION_CATEGORIES.map((selectionCategory) => selectionCategory.name)
    : [null]

  // Each difficulty held to its scale, with where the scale runs among the others
  const placed = difficulties.map(({ category, score }) => {
    // A scale the organization doesn't rate
    if (!scaleCategories.includes(category)) refuseWith('ProposalRatingScale')

    // The difficulty held to the difficulty's top, beside where its scale runs among the others
    return {
      place: scaleCategories.indexOf(category),
      difficulty: { category, score: scoreOnScale(score, difficultyTop) },
    }
  })

  // A scale scored twice
  if (new Set(placed.map(({ place }) => place)).size < placed.length) {
    refuseWith('ProposalRatingRepeatedScale')
  }

  // The beauty, and the difficulties in the order the scales run
  return {
    beauty: beautyScore,
    difficulties: placed
      .toSorted((first, second) => first.place - second.place)
      .map(({ difficulty }) => difficulty),
  }
}
