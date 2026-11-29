import { addressParams } from './support/address'
import { facetsCopy } from './support/archive-filters'
import { areaCopy, SELECTION_PATH } from './support/competitions'
import { pickPillAnswer, pickPillOption, pillOf } from './support/facets'
import {
  ALGEBRA,
  cardOf,
  GEOMETRY,
  headingOf,
  ON_OFFER_COUNT,
  OPENED,
  openPool,
  searchBox,
  selectionCopy,
  stubSelection,
} from './support/problem-selection'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

test.describe('the filter in the address', () => {
  test('carries the search and the facets in the address, and comes back to them on a reload', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // Searched
    await searchBox(page).fill('game')

    // Narrowed to the intermediate paper
    await pickPillOption(
      page,
      selectionCopy.filters.category,
      `${areaCopy.categories.intermediate} (6)`
    )

    // The intermediate problems
    await expect(page.getByRole('article')).toHaveCount(6)

    // The search and the category in the address, under the names links already shared carry
    await expect.poll(() => addressParams(page).toString()).toBe('q=game&category=intermediate')

    // Reloaded
    await page.reload()

    // The same problems
    await expect(page.getByRole('article')).toHaveCount(6, { timeout: SETTLE_TIMEOUT_MS })

    // And the search as it was typed
    await expect(searchBox(page)).toHaveValue('game')
  })

  test('leaves "Not selected" out of the address, keeping it through a step back but not a reload', async ({
    page,
  }) => {
    // A reviewer whose selection holds a finalized board and the drafts after it
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // Narrowed to what the board on screen does not hold
    await pickPillAnswer(page, selectionCopy.filters.state, selectionCopy.filters.notSelected)

    // A problem, opened
    await cardOf(page, OPENED).getByRole('link', { name: OPENED.title }).click()

    // Named alone in the address, "Not selected" nowhere in it
    await expect.poll(() => addressParams(page).toString()).toBe(`problem=${OPENED.id}`)

    // Back
    await page.goBack()

    // The pool, still leaving out what the first draft holds
    await expect(page.getByRole('article')).toHaveCount(ON_OFFER_COUNT - 2)

    // With "Not selected" still picked
    await expect(pillOf(page, selectionCopy.filters.notSelected)).toBeVisible()

    // Reloaded
    await page.reload()

    // Every live problem again
    await expect(page.getByRole('article')).toHaveCount(ON_OFFER_COUNT, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // "Not selected" let go, the pill naming its facet again
    await expect(pillOf(page, selectionCopy.filters.state)).toBeVisible()
  })

  test('keeps the filter in the address while a problem is open, and brings the pool back narrowed', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems
    await stubSelection(page, 'selection')

    // A link to the pool narrowed to algebra
    await page.goto(`${SELECTION_PATH}?area=algebra`)

    // The one algebra problem
    await expect(page.getByRole('article')).toHaveCount(1, { timeout: SETTLE_TIMEOUT_MS })

    // Opened
    await cardOf(page, ALGEBRA).getByRole('link', { name: ALGEBRA.title }).click()

    // Its page
    await expect(headingOf(page, ALGEBRA)).toBeVisible()

    // Named in the address beside the filter
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`area=algebra&problem=${ALGEBRA.id}`)

    // Its conversations, opened
    await page.getByRole('tab', { name: selectionCopy.detail.conversationsTab }).click()

    // Named in the address too, the filter still beside them
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`area=algebra&problem=${ALGEBRA.id}&tab=conversations`)

    // Back to the pool by the link on the problem's page
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // Under the filter alone
    await expect.poll(() => addressParams(page).toString()).toBe('area=algebra')

    // Still narrowed by it
    await expect(page.getByRole('article')).toHaveCount(1)
  })

  test('steps back through history to the filter each step held, with a problem open over the pool too', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // Narrowed to the intermediate paper
    await pickPillOption(
      page,
      selectionCopy.filters.category,
      `${areaCopy.categories.intermediate} (6)`
    )

    // A problem, opened
    await cardOf(page, OPENED).getByRole('link', { name: OPENED.title }).click()

    // Its page
    await expect(headingOf(page, OPENED)).toBeVisible()

    // Back to the pool by the link on the problem's page
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // Every filter, cleared
    await page.getByRole('button', { name: facetsCopy.clearFilters }).click()

    // Every live problem
    await expect(page.getByRole('article')).toHaveCount(ON_OFFER_COUNT)

    // Back
    await page.goBack()

    // Onto the problem, under the filter as it stood when the problem was opened
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`category=intermediate&problem=${OPENED.id}`)

    // Back again
    await page.goBack()

    // Onto the pool as it was narrowed
    await expect.poll(() => addressParams(page).toString()).toBe('category=intermediate')

    // Showing the intermediate problems again
    await expect(page.getByRole('article')).toHaveCount(6)

    // Without the one only for the advanced paper
    await expect(cardOf(page, GEOMETRY)).toHaveCount(0)
  })
})
