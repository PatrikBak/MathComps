import { assertNever } from '@/components/shared/utils/assert-never'

import { STEPS_PER_POINT } from './rating-scale'
import type { RatingScores, SelectionCategory, SelectionData } from './selection-types'

/**
 * The scale an aspect is scored on, from one to its top in steps of a tenth.
 */
type AspectScale = {
  /** The highest score on the scale. */
  top: number
}

/**
 * A proposal's beauty, as an aspect a reviewer scores.
 */
type BeautyAspect = AspectScale & {
  /** Marks the aspect as the beauty. */
  kind: 'beauty'
}

/**
 * A proposal's difficulty, for one category or naming none, as an aspect a reviewer scores.
 */
type DifficultyAspect = AspectScale & {
  /** Marks the aspect as a difficulty. */
  kind: 'difficulty'
  /** The category whose difficulty it is; null for the one difficulty naming no category. */
  category: SelectionCategory | null
}

/** One thing a reviewer scores a proposal on, on a scale of its own. */
export type RatingAspect = BeautyAspect | DifficultyAspect

/**
 * A view's aspects by how it heads them: the difficulties together under one heading where the view shows several
 * of them, and every other aspect on its own.
 */
export type HeadedAspects = {
  /** The aspects headed each on its own, in the order they read. */
  standalone: RatingAspect[]
  /** The difficulties headed together, in the order they read; none where the view shows one difficulty or none. */
  grouped: DifficultyAspect[]
}

/**
 * The name an aspect goes by among the others. The beauty and the difficulty naming no category take their kind's
 * name, and a category's difficulty adds the category's.
 */
export type RatingAspectKey = 'beauty' | 'difficulty' | `difficulty/${string}`

/**
 * Every aspect the selection's reviewers score a proposal on: its beauty, then its difficulty, once for each
 * category in the order they run where the selection rates it per category, else once naming no category.
 *
 * @param selection - The selection's categories, and how its reviewers rate beauty and difficulty.
 *
 * @returns The aspects, in the order they read.
 */
export function ratingAspects({
  categories,
  beautyTop,
  ratesDifficultyPerCategory,
  difficultyTop,
}: Pick<
  SelectionData,
  'categories' | 'beautyTop' | 'ratesDifficultyPerCategory' | 'difficultyTop'
>): RatingAspect[] {
  // The category each difficulty is for: every category, else one difficulty naming none
  const difficultyCategories: (SelectionCategory | null)[] = ratesDifficultyPerCategory
    ? categories
    : [null]

  // The beauty first, then each difficulty
  return [
    { kind: 'beauty', top: beautyTop },
    ...difficultyCategories.map(
      (category): DifficultyAspect => ({ kind: 'difficulty', category, top: difficultyTop })
    ),
  ]
}

/**
 * The aspects a paper's ratings show: the beauty, the difficulty of the paper's own category, and the difficulty
 * naming no category. A paper with no category shows every difficulty.
 *
 * @param aspects - Every aspect the selection rates, in the order they read.
 * @param paperCategory - The paper's category, by name; null for a paper with none.
 *
 * @returns The paper's aspects, in the order they read.
 */
export function paperAspects(
  aspects: readonly RatingAspect[],
  paperCategory: string | null
): RatingAspect[] {
  // Each aspect kept where the paper shows it
  return aspects.filter((aspect) => {
    // By the kind of aspect
    switch (aspect.kind) {
      // The beauty, on every paper
      case 'beauty':
        return true

      // A difficulty, on a paper of no category, or where it names no category or the paper's
      case 'difficulty':
        return (
          paperCategory === null ||
          aspect.category === null ||
          aspect.category.name === paperCategory
        )

      // Every kind is handled above
      default:
        return assertNever(aspect)
    }
  })
}

/**
 * Whether an aspect is one of the difficulties.
 *
 * @param aspect - The aspect.
 *
 * @returns True for a difficulty on any scale.
 */
function isDifficulty(aspect: RatingAspect): aspect is DifficultyAspect {
  // By the kind of aspect
  switch (aspect.kind) {
    case 'beauty':
      return false
    case 'difficulty':
      return true

    // Every kind is handled above
    default:
      return assertNever(aspect)
  }
}

/**
 * The name of the category a difficulty is for.
 *
 * @param aspect - The difficulty.
 *
 * @returns The category's name; null for the difficulty naming no category.
 */
function categoryNameOf(aspect: DifficultyAspect): string | null {
  // The category's name, where the difficulty is for one
  return aspect.category === null ? null : aspect.category.name
}

/**
 * Splits a view's aspects by how it heads them: the difficulties together where the view shows several of them,
 * else every aspect on its own.
 *
 * @param aspects - The aspects the view shows, the beauty before the difficulties.
 *
 * @returns The aspects headed each on its own, and the difficulties headed together.
 */
export function headedAspects(aspects: readonly RatingAspect[]): HeadedAspects {
  // The view's difficulties
  const difficulties = aspects.filter(isDifficulty)

  // One difficulty or none, headed on its own like the beauty
  if (difficulties.length <= 1) return { standalone: [...aspects], grouped: [] }

  // Every other aspect on its own, the difficulties together
  return { standalone: aspects.filter((aspect) => !isDifficulty(aspect)), grouped: difficulties }
}

/**
 * The name an aspect goes by among the others.
 *
 * @param aspect - The aspect.
 *
 * @returns Its key.
 */
export function aspectKey(aspect: RatingAspect): RatingAspectKey {
  // By the kind of aspect
  switch (aspect.kind) {
    // The beauty, by its kind's name
    case 'beauty':
      return 'beauty'

    // A difficulty, named after its category where it has one
    case 'difficulty':
      return aspect.category === null ? 'difficulty' : `difficulty/${aspect.category.name}`

    // Every kind is handled above
    default:
      return assertNever(aspect)
  }
}

/**
 * The score a reviewer gives one aspect.
 *
 * @param scores - The reviewer's scores.
 * @param aspect - The aspect.
 *
 * @returns The score; null where they give it none.
 */
export function scoreOn(scores: RatingScores, aspect: RatingAspect): number | null {
  // By the kind of aspect
  switch (aspect.kind) {
    // The beauty, as the reviewer scored it
    case 'beauty':
      return scores.beauty

    // A difficulty, scored on the scale of the aspect's category
    case 'difficulty':
      return (
        scores.difficulties.find((difficulty) => difficulty.category === categoryNameOf(aspect))
          ?.score ?? null
      )

    // Every kind is handled above
    default:
      return assertNever(aspect)
  }
}

/**
 * Options for {@link withScore}.
 */
type WithScoreOptions = {
  /** The reviewer's scores before the move. */
  scores: RatingScores
  /** The aspect whose score moves. */
  aspect: RatingAspect
  /** The aspect's score afterwards; null takes it back. */
  score: number | null
  /** Every aspect the selection rates, in the order they read. */
  aspects: readonly RatingAspect[]
}

/**
 * A reviewer's scores with one aspect's score moved, or taken back. The difficulties come out in the order the
 * aspects list their scales, so the scores never depend on which aspect was scored first.
 *
 * @param options - The scores, the aspect, its new score, and every aspect the selection rates.
 *
 * @returns The scores afterwards.
 */
export function withScore({ scores, aspect, score, aspects }: WithScoreOptions): RatingScores {
  // The aspect moved, by the name it goes by
  const movedKey = aspectKey(aspect)

  // The difficulty on each scale scored afterwards, in the order the scales run
  const difficulties = aspects.filter(isDifficulty).flatMap((scale) => {
    // The scale's score afterwards: the new one on the scale moved, the one given on every other
    const after = aspectKey(scale) === movedKey ? score : scoreOn(scores, scale)

    // Kept where the scale is scored
    return after === null ? [] : [{ category: categoryNameOf(scale), score: after }]
  })

  // The beauty afterwards, beside the difficulties
  return { beauty: movedKey === 'beauty' ? score : scores.beauty, difficulties }
}

/**
 * The average score the reviewers gave one aspect of a proposal, counting only those who scored it.
 *
 * @param ratings - The reviewers' scores of the proposal.
 * @param aspect - The aspect.
 *
 * @returns The average, or null while nobody has scored the aspect.
 */
export function averageScore(
  ratings: readonly RatingScores[],
  aspect: RatingAspect
): number | null {
  // The scores given to the aspect, the reviewers who gave none left out
  const scores = ratings.flatMap((rating) => {
    // The score this reviewer gave the aspect, if any
    const score = scoreOn(rating, aspect)

    // Kept where there is one
    return score === null ? [] : [score]
  })

  // None without a score
  if (scores.length === 0) return null

  // The scores summed in whole tenths, so two equal averages come out the same number
  const tenths = scores.reduce((sum, score) => sum + Math.round(score * STEPS_PER_POINT), 0)

  // Their average, back in whole scores
  return tenths / (scores.length * STEPS_PER_POINT)
}
