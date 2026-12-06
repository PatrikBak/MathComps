import {
  BOARD_PARAM,
  detailQuery,
} from '@/components/features/problem-selection/model/selection-routes'

import messages from '../messages/en.json'
import { addressOf, addressParams } from './support/address'
import { facetsCopy } from './support/archive-filters'
import { SELECTION_PATH } from './support/competitions'
import { pickPillAnswer, pickPillOption, pillOf } from './support/facets'
import { openInNewTab } from './support/interaction'
import {
  ALGEBRA,
  boardMenu,
  cardOf,
  DRAFT_BOARD,
  GEOMETRY,
  headingOf,
  LATER_DRAFT,
  ON_OFFER_COUNT,
  OPENED,
  openPool,
  pickBoard,
  searchBox,
  selectionCopy,
  slotOf,
  stubSelection,
} from './support/problem-selection'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The address's parameter naming the first draft, the board most replies put on screen first. */
const ON_FIRST_DRAFT = `${BOARD_PARAM}=${DRAFT_BOARD.id}`

/** The later draft's spare paper, which no other board holds. */
const SPARE = LATER_DRAFT.papers[2]

test.describe('the board in the address', () => {
  test('names the board on screen in the address, and keeps a board picked on screen through a reload', async ({
    page,
  }) => {
    // A reviewer whose selection holds a finalized board and the drafts after it
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // The first draft on screen, named in the address
    await expect.poll(() => addressParams(page).get(BOARD_PARAM)).toBe(DRAFT_BOARD.id)

    // The later draft, picked
    await pickBoard(page, DRAFT_BOARD, LATER_DRAFT)

    // Named in the address in its place
    await expect.poll(() => addressParams(page).get(BOARD_PARAM)).toBe(LATER_DRAFT.id)

    // Reloaded
    await page.reload()

    // The later draft still on screen
    await expect(boardMenu(page, LATER_DRAFT)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
  })

  test('puts on screen the board holding the paper a link names, and names that board in the address', async ({
    page,
  }) => {
    // A reviewer whose selection holds a finalized board and the drafts after it
    await stubSelection(page, 'selection')

    // A link to the later draft's spare paper, naming no board
    await page.goto(
      `${SELECTION_PATH}?${detailQuery({ kind: 'paper', id: SPARE.id, tab: undefined })}`
    )

    // The paper's page
    await expect(page.getByRole('heading', { level: 2, name: SPARE.name })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Beside the board holding it
    await expect(boardMenu(page, LATER_DRAFT)).toBeVisible()

    // That board named in the address
    await expect.poll(() => addressParams(page).get(BOARD_PARAM)).toBe(LATER_DRAFT.id)
  })

  test('keeps the board a link names on screen beside a paper another board holds', async ({
    page,
  }) => {
    // A reviewer whose selection holds a finalized board and the drafts after it
    await stubSelection(page, 'selection')

    // A link to the later draft's spare paper, with the first draft on screen
    await page.goto(
      `${SELECTION_PATH}?${ON_FIRST_DRAFT}&${detailQuery({ kind: 'paper', id: SPARE.id, tab: undefined })}`
    )

    // The paper's page
    await expect(page.getByRole('heading', { level: 2, name: SPARE.name })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Beside the first draft, as the link names it
    await expect(boardMenu(page, DRAFT_BOARD)).toBeVisible()
  })

  test('keeps a slot waiting through a step back onto the board it waits on', async ({ page }) => {
    // A reviewer whose first draft has empty slots
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // The second elementary slot, which stands empty, picked to wait for a problem
    await slotOf(page, 'E2').getByRole('button').click()

    // Waiting
    await expect(slotOf(page, 'E2').getByRole('button')).toHaveAttribute('aria-pressed', 'true')

    // A problem, opened
    await cardOf(page, OPENED).getByRole('link', { name: OPENED.title }).click()

    // Its page
    await expect(headingOf(page, OPENED)).toBeVisible()

    // Back
    await page.goBack()

    // The pool again, the first draft still on screen
    await expect(boardMenu(page, DRAFT_BOARD)).toBeVisible()

    // With the slot still waiting
    await expect(slotOf(page, 'E2').getByRole('button')).toHaveAttribute('aria-pressed', 'true')
  })

  test('steps back through history to the board each step showed', async ({ page }) => {
    // A reviewer whose selection holds a finalized board and the drafts after it
    await stubSelection(page, 'selection')

    // The pool, the first draft on screen
    await openPool(page)

    // A problem, opened
    await cardOf(page, OPENED).getByRole('link', { name: OPENED.title }).click()

    // Its page
    await expect(headingOf(page, OPENED)).toBeVisible()

    // Back to the pool by the link on the problem's page
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // The later draft, picked
    await pickBoard(page, DRAFT_BOARD, LATER_DRAFT)

    // Back
    await page.goBack()

    // Onto the problem
    await expect(headingOf(page, OPENED)).toBeVisible()

    // With the first draft on screen, as it was then
    await expect(boardMenu(page, DRAFT_BOARD)).toBeVisible()
  })
})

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
      `${messages.competitionCategories.intermediate} (6)`
    )

    // The intermediate problems
    await expect(page.getByRole('article')).toHaveCount(6)

    // The search and the category in the address, under the names links already shared carry
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`${ON_FIRST_DRAFT}&q=game&category=intermediate`)

    // Reloaded
    await page.reload()

    // The same problems
    await expect(page.getByRole('article')).toHaveCount(6, { timeout: SETTLE_TIMEOUT_MS })

    // And the search as it was typed
    await expect(searchBox(page)).toHaveValue('game')
  })

  test('carries "Not selected" in the address beside the board, and comes back to it on a reload', async ({
    page,
  }) => {
    // A reviewer whose selection holds a finalized board and the drafts after it
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // Narrowed to what the board on screen does not hold
    await pickPillAnswer(page, selectionCopy.filters.state, selectionCopy.filters.notSelected)

    // Named in the address beside the board it follows
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`${ON_FIRST_DRAFT}&state=notSelected`)

    // Reloaded
    await page.reload()

    // Still leaving out what the first draft holds
    await expect(page.getByRole('article')).toHaveCount(ON_OFFER_COUNT - 2, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // With "Not selected" still picked
    await expect(pillOf(page, selectionCopy.filters.notSelected)).toBeVisible()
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

    // Named in the address beside the filter and the board
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`area=algebra&${ON_FIRST_DRAFT}&problem=${ALGEBRA.id}`)

    // Its conversations, opened
    await page.getByRole('tab', { name: selectionCopy.detail.conversationsTab }).click()

    // Named in the address too, the filter and the board still beside them
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`area=algebra&${ON_FIRST_DRAFT}&problem=${ALGEBRA.id}&tab=conversations`)

    // Back to the pool by the link on the problem's page
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // Under the filter and the board alone
    await expect.poll(() => addressParams(page).toString()).toBe(`area=algebra&${ON_FIRST_DRAFT}`)

    // Still narrowed by it
    await expect(page.getByRole('article')).toHaveCount(1)
  })

  test('opens a problem in a new tab under the filter, and leads a new tab back to the pool under it too', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems
    await stubSelection(page, 'selection')

    // A link to the pool narrowed to two categories at once
    await page.goto(`${SELECTION_PATH}?category=elementary&category=advanced`)

    // The algebra problem and the geometry one alone
    await expect(page.getByRole('article')).toHaveCount(2, { timeout: SETTLE_TIMEOUT_MS })

    // Once the address names the board on screen
    await expect.poll(() => addressParams(page).get(BOARD_PARAM)).toBe(DRAFT_BOARD.id)

    // The pool's address, the filter and the board in it
    const poolAddress = addressOf(page)

    // The algebra problem's address under the filter and the board
    const algebraAddress = `${poolAddress}&problem=${ALGEBRA.id}`

    // The algebra problem's link
    const cardLink = cardOf(page, ALGEBRA).getByRole('link', { name: ALGEBRA.title })

    // Leading to the problem under the filter and the board
    await expect(cardLink).toHaveAttribute('href', algebraAddress)

    // Opened in a new tab
    await openInNewTab(cardLink, algebraAddress)

    // The problem, opened in this tab
    await cardLink.click()

    // Its page
    await expect(headingOf(page, ALGEBRA)).toBeVisible()

    // The link back to the pool
    const backLink = page.getByRole('link', { name: selectionCopy.detail.backToPool })

    // Leading to the pool under the filter and the board
    await expect(backLink).toHaveAttribute('href', poolAddress)

    // Opened in a new tab
    await openInNewTab(backLink, poolAddress)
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
      `${messages.competitionCategories.intermediate} (6)`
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
      .toBe(`${ON_FIRST_DRAFT}&category=intermediate&problem=${OPENED.id}`)

    // Back again
    await page.goBack()

    // Onto the pool as it was narrowed
    await expect
      .poll(() => addressParams(page).toString())
      .toBe(`${ON_FIRST_DRAFT}&category=intermediate`)

    // Showing the intermediate problems again
    await expect(page.getByRole('article')).toHaveCount(6)

    // Without the one only for the advanced paper
    await expect(cardOf(page, GEOMETRY)).toHaveCount(0)
  })
})
