import { describe, expect, it } from 'vitest'

import {
  averageScore,
  paperAspects,
  type RatingAspect,
  ratingAspects,
  withScore,
} from '../rating-aspects'

/** The selection's first category. */
const JUNIOR = { name: 'Junior', hostedCategory: null }

/** The selection's second category. */
const SENIOR = { name: 'Senior', hostedCategory: null }

/** The categories of a selection, Junior before Senior. */
const CATEGORIES = [JUNIOR, SENIOR]

/** The aspects of a selection rating a difficulty per category: beauty up to 5, Junior and Senior each up to 6. */
const CATEGORY_ASPECTS = ratingAspects({
  categories: CATEGORIES,
  beautyTop: 5,
  ratesDifficultyPerCategory: true,
  difficultyTop: 6,
})

/** The aspects of a selection rating one difficulty naming no category: beauty and difficulty each up to 5. */
const ONE_DIFFICULTY_ASPECTS = ratingAspects({
  categories: CATEGORIES,
  beautyTop: 5,
  ratesDifficultyPerCategory: false,
  difficultyTop: 5,
})

/**
 * Finds one of the aspects of a selection rating a difficulty per category.
 *
 * @param category - The category whose difficulty to find; null for the beauty.
 *
 * @returns The aspect.
 */
function aspectOf(category: string | null): RatingAspect {
  // The beauty, or the category's difficulty
  const aspect = CATEGORY_ASPECTS.find((candidate) =>
    category === null
      ? candidate.kind === 'beauty'
      : candidate.kind === 'difficulty' && candidate.category?.name === category
  )

  // A category the test asks for that the selection doesn't rate
  if (aspect === undefined) throw new Error(`No aspect for ${category}`)

  // The aspect
  return aspect
}

describe('ratingAspects', () => {
  it('gives the beauty, then a difficulty per category in the order they run, or one naming no category', () => {
    // The aspects of a selection rating per category, and of one rating a single difficulty
    expect([CATEGORY_ASPECTS, ONE_DIFFICULTY_ASPECTS]).toEqual([
      [
        { kind: 'beauty', top: 5 },
        { kind: 'difficulty', category: JUNIOR, top: 6 },
        { kind: 'difficulty', category: SENIOR, top: 6 },
      ],
      [
        { kind: 'beauty', top: 5 },
        { kind: 'difficulty', category: null, top: 5 },
      ],
    ])
  })
})

describe('paperAspects', () => {
  it("shows a paper its own category's difficulty, or every difficulty where it has no category", () => {
    // The aspects of a Junior paper
    const junior = paperAspects(CATEGORY_ASPECTS, 'Junior')

    // The aspects of a paper with no category
    const uncategorized = paperAspects(CATEGORY_ASPECTS, null)

    // The beauty and Junior's difficulty on the Junior paper
    expect(junior).toEqual([aspectOf(null), aspectOf('Junior')])

    // Everything on the paper with no category
    expect(uncategorized).toEqual(CATEGORY_ASPECTS)
  })

  it('shows the one difficulty naming no category on a paper of a category', () => {
    // The aspects of a Junior paper in a selection rating one difficulty
    const junior = paperAspects(ONE_DIFFICULTY_ASPECTS, 'Junior')

    // The beauty and the one difficulty
    expect(junior).toEqual(ONE_DIFFICULTY_ASPECTS)
  })
})

describe('withScore', () => {
  it('keeps the difficulties in the order the scales run, whichever was scored first', () => {
    // Senior scored, then Junior
    const scores = withScore({
      scores: { beauty: null, difficulties: [{ category: 'Senior', score: 6 }] },
      aspect: aspectOf('Junior'),
      score: 2.5,
      aspects: CATEGORY_ASPECTS,
    })

    // Junior first, as the scales run
    expect(scores).toEqual({
      beauty: null,
      difficulties: [
        { category: 'Junior', score: 2.5 },
        { category: 'Senior', score: 6 },
      ],
    })
  })

  it('drops a difficulty taken back, and leaves the difficulties alone when the beauty moves', () => {
    // Junior and Senior scored, with a beauty
    const before = {
      beauty: 3,
      difficulties: [
        { category: 'Junior', score: 2 },
        { category: 'Senior', score: 4 },
      ],
    }

    // Junior taken back
    const takenBack = withScore({
      scores: before,
      aspect: aspectOf('Junior'),
      score: null,
      aspects: CATEGORY_ASPECTS,
    })

    // The beauty moved instead
    const rescored = withScore({
      scores: before,
      aspect: aspectOf(null),
      score: 4.5,
      aspects: CATEGORY_ASPECTS,
    })

    // Senior alone left beside the beauty
    expect(takenBack).toEqual({ beauty: 3, difficulties: [{ category: 'Senior', score: 4 }] })

    // The beauty moved, both difficulties as they were
    expect(rescored).toEqual({ ...before, beauty: 4.5 })
  })
})

describe('averageScore', () => {
  it('averages each aspect over the reviewers who scored it, and is none while nobody has', () => {
    // Two reviewers scoring beauty, the second leaving Junior out
    const ratings = [
      {
        beauty: 4,
        difficulties: [
          { category: 'Junior', score: 2 },
          { category: 'Senior', score: 5 },
        ],
      },
      { beauty: 5, difficulties: [{ category: 'Senior', score: 6 }] },
    ]

    // The averages of beauty, of Junior, of Senior, and of beauty over no ratings
    const averages = [
      averageScore(ratings, aspectOf(null)),
      averageScore(ratings, aspectOf('Junior')),
      averageScore(ratings, aspectOf('Senior')),
      averageScore([], aspectOf(null)),
    ]

    // Beauty over both, Junior over the one who gave it, Senior over both, and nothing over nobody
    expect(averages).toEqual([4.5, 2, 5.5, null])
  })

  it('gives the same scores the same average whatever order they come in', () => {
    // Three beauties
    const beauties = [3.1, 3.2, 3.3]

    // The beauties in one order, and the other way round
    const orders = [beauties, beauties.toReversed()]

    // The beauty's average over each order, every rating scoring the beauty alone
    const averages = orders.map((order) =>
      averageScore(
        order.map((beauty) => ({ beauty, difficulties: [] })),
        aspectOf(null)
      )
    )

    // Both exactly 3.2
    expect(averages).toEqual([3.2, 3.2])
  })
})
