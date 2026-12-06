import type { Locator, Page } from '@playwright/test'

import type { Proposal } from '@/components/features/problem-selection/model/selection-types'

import messages from '../../messages/en.json'
import { cardOf, selectionCopy, selectionText } from './problem-selection'

/** The rating copy. */
export const ratingsCopy = selectionCopy.ratings

/**
 * What the page calls each of the selection's categories, in the order they run: the hosted levels by the levels'
 * names, and C by its own.
 */
export const CATEGORY_LABELS = [
  messages.competitionCategories.elementary,
  messages.competitionCategories.intermediate,
  messages.competitionCategories.advanced,
  'C',
]

/**
 * The mark on a problem's card counting the reviewers who rated it.
 *
 * @param page - The page.
 * @param proposal - The problem.
 * @param count - How many reviewers the mark says rated it.
 *
 * @returns The mark.
 */
export function ratingsMark(page: Page, proposal: Proposal, count: number): Locator {
  // The card's button saying how many rated the problem
  return cardOf(page, proposal).getByRole('button', {
    name: selectionText('ratings.ratedBy', { count }),
  })
}

/**
 * A category's difficulty named in full, as assistive tech reads its bar and its column.
 *
 * @param category - What the page calls the category.
 *
 * @returns The name.
 */
export function categoryDifficulty(category: string): string {
  // The difficulty, named with its category
  return selectionText('ratings.difficultyOf', { category })
}

/**
 * One aspect's bar of scores in a problem's menu.
 *
 * @param scope - Where the bar is: the page with the menu open, or a group of the menu's bars.
 * @param aspect - What the aspect is called.
 *
 * @returns The bar.
 */
export function scoreBar(scope: Locator | Page, aspect: string): Locator {
  // The slider named exactly for the aspect, one category's never standing in for another's
  return scope.getByRole('slider', { name: aspect, exact: true })
}

/**
 * A point on a bar of scores, from its top-left corner.
 */
type BarPoint = {
  /** How far right of the bar's left edge. */
  x: number
  /** How far below the bar's top edge. */
  y: number
}

/**
 * Where a step sits along a bar of scores: in the middle of the stretch it fills past the step below, the bar running
 * from no score at its left edge to its scale's top at its right.
 *
 * @param bar - The bar.
 * @param score - The step.
 * @param top - The highest score on the bar's scale.
 *
 * @returns The point.
 */
async function stepPoint(bar: Locator, score: number, top: number): Promise<BarPoint> {
  // The bar holding still once the menu has opened
  await bar.click({ trial: true })

  // The bar's box
  const box = await bar.boundingBox()

  // A bar that isn't on screen has no steps to press
  if (box === null) throw new Error('The bar is not on screen')

  // A quarter of a whole score short of the step, halfway down the bar
  return { x: (box.width * (score - 0.25)) / top, y: box.height / 2 }
}

/**
 * A point on the page, from its top-left corner.
 */
type PagePoint = {
  /** How far right of the page's left edge. */
  x: number
  /** How far below the page's top edge. */
  y: number
}

/**
 * Where a step sits on the page, at the point {@link stepPoint} gives along its bar.
 *
 * @param bar - The bar.
 * @param score - The step.
 * @param top - The highest score on the bar's scale.
 *
 * @returns The point.
 */
export async function stepOnPage(bar: Locator, score: number, top: number): Promise<PagePoint> {
  // Where the step sits along the bar, once the bar holds still
  const point = await stepPoint(bar, score, top)

  // The bar's box
  const box = await bar.boundingBox()

  // A bar that isn't on screen has no steps on the page
  if (box === null) throw new Error('The bar is not on screen')

  // The step, offset by the bar's corner
  return { x: box.x + point.x, y: box.y + point.y }
}

/**
 * Presses one step along a bar of scores.
 *
 * @param bar - The bar.
 * @param score - The step.
 * @param top - The highest score on the bar's scale.
 */
export async function pressStep(bar: Locator, score: number, top: number): Promise<void> {
  // The step clicked
  await bar.click({ position: await stepPoint(bar, score, top) })
}

/**
 * How much of a bar of scores its fill covers.
 *
 * @param bar - The bar.
 *
 * @returns The fill's width, as a share of the bar's.
 */
export function fillShare(bar: Locator): Promise<number> {
  // The fill's width over the bar's, the fill being the bar's first child
  return bar.evaluate(
    (element) =>
      (element.firstElementChild?.getBoundingClientRect().width ?? 0) /
      element.getBoundingClientRect().width
  )
}
