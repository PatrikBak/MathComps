import type { Locator, Page } from '@playwright/test'

import {
  DETAIL_TAB_PARAM,
  detailQuery,
  POOL_VIEW_PARAM,
} from '@/components/features/problem-selection/model/selection-routes'
import type { Proposal } from '@/components/features/problem-selection/model/selection-types'

import messages from '../messages/en.json'
import { locationParam } from './support/address'
import { READER_NAME } from './support/comments'
import { SELECTION_PATH } from './support/competitions'
import { selectedTab } from './support/interaction'
import { horizontalEdgesOf } from './support/layout'
import {
  ALGEBRA,
  BILINGUAL,
  FIRST,
  GEOMETRY,
  headingOf,
  LATER_DRAFT,
  OPENED,
  openPool,
  OTHER_RATER,
  READY,
  searchBox,
  selectionCopy,
  selectionText,
  stubSelection,
  switchElementaryOn,
  UNWRITTEN,
} from './support/problem-selection'
import {
  CATEGORY_LABELS,
  categoryDifficulty,
  ratingsCopy,
  ratingsMark,
} from './support/selection-ratings'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The advanced paper of the later draft, {@link GEOMETRY} its one problem. */
const ADVANCED = LATER_DRAFT.papers[1]

/**
 * Every problem the pool offers, in the order its cards run under the first draft: {@link FIRST} in E1, then
 * {@link ALGEBRA}, recommended for the elementary paper; {@link READY} in I2, then the rest recommended for the
 * intermediate paper, by number; {@link GEOMETRY} under the advanced paper.
 */
const IN_POOL_ORDER = [FIRST, ALGEBRA, READY, BILINGUAL, OPENED, UNWRITTEN, GEOMETRY]

/**
 * The table of the problems' ratings on screen.
 *
 * @param page - The page.
 *
 * @returns The table.
 */
function ratingsTable(page: Page): Locator {
  // The page's only table named for the ratings
  return page.getByRole('table', { name: ratingsCopy.tableLabel })
}

/**
 * The heading of each row of the ratings table, naming its problem.
 *
 * @param page - The page.
 *
 * @returns The row headings, in the rows' order.
 */
function rowHeadings(page: Page): Locator {
  // Every row heading in the table
  return ratingsTable(page).getByRole('rowheader')
}

/**
 * A problem's row in the ratings table.
 *
 * @param page - The page.
 * @param proposal - The problem.
 *
 * @returns The row.
 */
function rowOf(page: Page, proposal: Proposal): Locator {
  // The table's only row naming the problem
  return ratingsTable(page).getByRole('row').filter({ hasText: proposal.title })
}

/**
 * A column's header in the ratings table.
 *
 * @param page - The page.
 * @param name - What the column is called.
 *
 * @returns The header.
 */
function columnHeader(page: Page, name: string): Locator {
  // The table's only header named exactly so, a category's difficulty never standing in for the plain one
  return ratingsTable(page).getByRole('columnheader', { name, exact: true })
}

/**
 * The button ordering the ratings table by a column.
 *
 * @param page - The page.
 * @param name - What the column is called.
 *
 * @returns The button.
 */
function sortHeader(page: Page, name: string): Locator {
  // The button in the column's header
  return columnHeader(page, name).getByRole('button')
}

test.describe('who rated a problem', () => {
  test('shows who rated a problem and how, behind its count, with the average of each aspect', async ({
    page,
  }) => {
    // The algebra problem, rated by another reviewer on its beauty alone and by the reader on every aspect
    await stubSelection(page, 'selection')

    // The pool
    await openPool(page)

    // The count, hovered
    await ratingsMark(page, ALGEBRA, 2).hover()

    // The header, a row per reviewer with a dash for a score left out, and each aspect's average over who scored it
    await expect(page.getByRole('tooltip').getByRole('row')).toHaveText([
      `${ratingsCopy.name}${ratingsCopy.beauty}${ratingsCopy.difficulty}`,
      `${OTHER_RATER}3.5–`,
      `${READER_NAME}5.02.0`,
      `${ratingsCopy.average}4.252.0`,
    ])
  })

  test("heads every category's difficulty together behind the count, each named by its category, where an organization rates one per category", async ({
    page,
  }) => {
    // The algebra problem, rated by another reviewer on its beauty and the intermediate category's difficulty, and by
    // the reader on its beauty and the elementary category's and C's difficulties
    await stubSelection(page, 'ratedPerCategory')

    // The pool
    await openPool(page)

    // The count, hovered
    await ratingsMark(page, ALGEBRA, 2).hover()

    // The header in two rows, each category beneath the difficulties' heading, then a row per reviewer and each
    // aspect's average
    await expect(page.getByRole('tooltip').getByRole('row')).toHaveText([
      `${ratingsCopy.name}${ratingsCopy.beauty}${ratingsCopy.difficulty}`,
      CATEGORY_LABELS.join(''),
      `${OTHER_RATER}3.5–4.0––`,
      `${READER_NAME}3.02.0––5.0`,
      `${ratingsCopy.average}3.252.04.0–5.0`,
    ])
  })
})

test.describe('the ratings table', () => {
  test('lays the pool out as a table of its ratings, kept in the address so Back from a problem lands on it', async ({
    page,
  }) => {
    // A selection some of whose problems on offer are rated
    await stubSelection(page, 'rated')

    // The pool
    await openPool(page)

    // The cards in the pool's order
    await expect(page.getByRole('article')).toContainText(
      IN_POOL_ORDER.map((proposal) => proposal.title)
    )

    // Laid out as ratings
    await page
      .getByRole('radiogroup', { name: selectionCopy.pool.views.label })
      .getByRole('radio', { name: selectionCopy.pool.views.ratings })
      .click()

    // A row per problem on offer, in the order the cards ran
    await expect(rowHeadings(page)).toHaveText(IN_POOL_ORDER.map((proposal) => proposal.title))

    // In the cards' place
    await expect(page.getByRole('article')).toHaveCount(0)

    // Named in the address
    await expect.poll(() => locationParam(page, POOL_VIEW_PARAM)).toBe('ratings')

    // The pool searched for the algebra problem
    await searchBox(page).fill(ALGEBRA.title)

    // The table narrowed to the algebra problem
    await expect(rowHeadings(page)).toHaveText([ALGEBRA.title])

    // The algebra problem's row
    const row = rowOf(page, ALGEBRA)

    // How big the row is
    const box = await row.boundingBox()

    // A row not laid out has no right end to press
    if (!box) throw new Error("The algebra problem's row is not laid out")

    // Pressed at its right end, on the count of its raters, away from the problem's name
    await row.click({ position: { x: box.width - 4, y: box.height / 2 } })

    // The problem's own page
    await expect(headingOf(page, ALGEBRA)).toBeVisible()

    // Back
    await page.goBack()

    // The table again, still narrowed
    await expect(rowHeadings(page)).toHaveText([ALGEBRA.title])

    // Focus on the problem's name
    await expect(rowOf(page, ALGEBRA).getByRole('link')).toBeFocused()

    // The problem again, from its name
    await rowOf(page, ALGEBRA).getByRole('link').click()

    // Left by the page's own way back to the pool
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // The table once more, still narrowed
    await expect(rowHeadings(page)).toHaveText([ALGEBRA.title])
  })

  test("keeps the pool's order on coming back from a problem that changed it, and offers to set it again", async ({
    page,
  }) => {
    // A selection whose geometry problem, recommended for the advanced category alone, comes last in the pool
    await stubSelection(page, 'selection')

    // The pool, laid out as ratings by its address
    await page.goto(`${SELECTION_PATH}?${POOL_VIEW_PARAM}=ratings`)

    // The geometry problem's row last
    await expect(rowHeadings(page).last()).toHaveText(GEOMETRY.title, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Opened from its row
    await rowOf(page, GEOMETRY).getByRole('link').click()

    // The geometry problem's own page
    await expect(headingOf(page, GEOMETRY)).toBeVisible()

    // The elementary category switched on for the geometry problem through its page's menu, the board's elementary
    // paper running first
    await switchElementaryOn(page, page, GEOMETRY)

    // Back to the table
    await page.goBack()

    // The geometry problem's row still last
    await expect(rowHeadings(page).last()).toHaveText(GEOMETRY.title)

    // The button setting the order again
    const resort = page.getByRole('button', { name: selectionText('pool.resort') })

    // The button offered
    await expect(resort).toBeVisible()

    // Pressed
    await resort.click()

    // The row among the elementary problems, after the problem in the elementary paper's slot and the algebra problem
    await expect(rowHeadings(page).nth(2)).toHaveText(GEOMETRY.title)
  })

  test('shows behind an average who gave that aspect a score, leaving out who scored only other aspects', async ({
    page,
  }) => {
    // A selection whose algebra problem another reviewer scored on beauty alone, and the reader on its beauty and its
    // difficulty
    await stubSelection(page, 'rated')

    // The pool, laid out as ratings by its address
    await page.goto(`${SELECTION_PATH}?${POOL_VIEW_PARAM}=ratings`)

    // The algebra problem's difficulty, hovered
    await rowOf(page, ALGEBRA)
      .getByRole('cell')
      .nth(2)
      .getByRole('button')
      .hover({ timeout: SETTLE_TIMEOUT_MS })

    // The difficulty alone, given by the reader alone, and its average
    await expect(page.getByRole('tooltip').getByRole('row')).toHaveText([
      `${ratingsCopy.name}${ratingsCopy.difficulty}`,
      `${READER_NAME}2.0`,
      `${ratingsCopy.average}2.0`,
    ])
  })

  test("previews a problem's statement from the icon before its name, a press on the icon opening nothing", async ({
    page,
  }) => {
    // A selection some of whose problems on offer are rated
    await stubSelection(page, 'rated')

    // The pool, laid out as ratings by its address
    await page.goto(`${SELECTION_PATH}?${POOL_VIEW_PARAM}=ratings`)

    // The algebra problem's preview
    const preview = rowOf(page, ALGEBRA).getByRole('button', {
      name: selectionText('text.preview'),
    })

    // Hovered
    await preview.hover({ timeout: SETTLE_TIMEOUT_MS })

    // The algebra problem's statement
    await expect(page.getByRole('tooltip')).toContainText(`Part 1 of problem ${ALGEBRA.number}.`)

    // Pressed, which leaves the problem shut
    await preview.click()

    // The first problem, opened from its name
    await rowOf(page, FIRST).getByRole('link').click()

    // The first problem's own page
    await expect(headingOf(page, FIRST)).toBeVisible()

    // Back
    await page.goBack()

    // The table, one step back, so the press on the preview opened no page between the two
    await expect(rowHeadings(page)).toHaveText(IN_POOL_ORDER.map((proposal) => proposal.title))
  })

  test("opens in the pool's order, then orders the rows by an aspect from the highest, and then the other way round, the problems nobody scored last either way", async ({
    page,
  }) => {
    // A selection some of whose problems on offer are rated
    await stubSelection(page, 'rated')

    // The pool, laid out as ratings by its address
    await page.goto(`${SELECTION_PATH}?${POOL_VIEW_PARAM}=ratings`)

    // In the pool's order
    await expect(rowHeadings(page)).toHaveText(
      IN_POOL_ORDER.map((proposal) => proposal.title),
      {
        timeout: SETTLE_TIMEOUT_MS,
      }
    )

    // Ordered by beauty
    await sortHeader(page, ratingsCopy.beauty).click()

    // 5, 4.25 and 3, then the problems nobody scored on beauty in the pool's order
    await expect(rowHeadings(page)).toHaveText(
      [BILINGUAL, ALGEBRA, GEOMETRY, FIRST, READY, OPENED, UNWRITTEN].map(
        (proposal) => proposal.title
      )
    )

    // Turned round
    await sortHeader(page, ratingsCopy.beauty).click()

    // 3, 4.25 and 5, the problems nobody scored still last
    await expect(rowHeadings(page)).toHaveText(
      [GEOMETRY, ALGEBRA, BILINGUAL, FIRST, READY, OPENED, UNWRITTEN].map(
        (proposal) => proposal.title
      )
    )
  })

  test("puts a paper's ratings on its second tab, as the pool orders its views, named in the address, which Back from a problem lands on as it was left", async ({
    page,
  }) => {
    // A selection some of whose problems on offer are rated
    await stubSelection(page, 'rated')

    // The advanced paper of the later draft
    await page.goto(
      `${SELECTION_PATH}?${detailQuery({ kind: 'paper', id: ADVANCED.id, tab: undefined })}`
    )

    // The paper's tabs
    const tabs = page.getByRole('tablist', { name: selectionCopy.paper.tabsLabel }).getByRole('tab')

    // The ratings tab, the second of them
    await expect(tabs.nth(1)).toHaveAccessibleName(selectionCopy.paper.ratingsTab, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The ratings, picked
    await tabs.nth(1).click()

    // Named in the address
    await expect.poll(() => locationParam(page, DETAIL_TAB_PARAM)).toBe('ratings')

    // The paper's one problem
    await expect(rowHeadings(page)).toHaveText([GEOMETRY.title])

    // The problem's number, its beauty, its difficulty and how many rated it
    await expect(rowOf(page, GEOMETRY).getByRole('cell')).toHaveText(['6', '3.0', '5.0', '1'])

    // Ordered by beauty
    await sortHeader(page, ratingsCopy.beauty).click()

    // The problem, opened from its name
    await rowOf(page, GEOMETRY).getByRole('link').click()

    // The problem's own page
    await expect(headingOf(page, GEOMETRY)).toBeVisible()

    // Back
    await page.goBack()

    // The paper again, on its ratings
    await expect(selectedTab(page, selectionCopy.paper.tabsLabel)).toContainText(
      selectionCopy.paper.ratingsTab
    )

    // The paper's one problem in the table
    await expect(rowHeadings(page)).toHaveText([GEOMETRY.title])

    // Focus on the problem's name
    await expect(rowOf(page, GEOMETRY).getByRole('link')).toBeFocused()

    // Still ordered by beauty, from the best
    await expect(columnHeader(page, ratingsCopy.beauty)).toHaveAttribute('aria-sort', 'descending')
  })

  test('gives each category its own difficulty column under one heading, each column ordering the rows on its own', async ({
    page,
  }) => {
    // An organization rating a difficulty per category, whose algebra problem has the better beauty and C's
    // difficulty at 5, and whose geometry problem has C's at 6
    await stubSelection(page, 'ratedPerCategory')

    // The pool, laid out as ratings by its address
    await page.goto(`${SELECTION_PATH}?${POOL_VIEW_PARAM}=ratings`)

    // The algebra problem's number, its beauty, its difficulty in each category in the order they run, and how many
    // rated it
    await expect(rowOf(page, ALGEBRA).getByRole('cell')).toHaveText(
      ['8', '3.25', '2.0', '4.0', '–', '5.0', '2'],
      { timeout: SETTLE_TIMEOUT_MS }
    )

    // The difficulty heading's edges, the first category column's left one, and the last category column's right one
    const [left, right] = await horizontalEdgesOf(columnHeader(page, ratingsCopy.difficulty))
    const [firstLeft] = await horizontalEdgesOf(
      columnHeader(page, categoryDifficulty(messages.competitionCategories.elementary))
    )
    const [, lastRight] = await horizontalEdgesOf(columnHeader(page, categoryDifficulty('C')))

    // The difficulty heading over exactly the categories' columns
    expect(left).toBeCloseTo(firstLeft, 0)
    expect(right).toBeCloseTo(lastRight, 0)

    // Ordered by C's difficulty, its column named for assistive tech with its category
    await sortHeader(page, categoryDifficulty('C')).click()

    // 6 and 5, then the problems nobody scored on C in the pool's order
    await expect(rowHeadings(page)).toHaveText(
      [GEOMETRY, ALGEBRA, FIRST, READY, BILINGUAL, OPENED, UNWRITTEN].map(
        (proposal) => proposal.title
      )
    )
  })

  test("shows a paper of a category its own category's difficulty alone, called plainly the difficulty", async ({
    page,
  }) => {
    // An organization rating a difficulty per category, whose geometry problem has the advanced category's difficulty
    // at 5 and C's at 6
    await stubSelection(page, 'ratedPerCategory')

    // The ratings of the advanced paper of the later draft
    await page.goto(
      `${SELECTION_PATH}?${detailQuery({ kind: 'paper', id: ADVANCED.id, tab: 'ratings' })}`
    )

    // The paper's one problem, with its number, its beauty, the advanced category's difficulty and how many rated it
    await expect(rowOf(page, GEOMETRY).getByRole('cell')).toHaveText(['6', '3.0', '5.0', '1'], {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The difficulty's column, named plainly
    await expect(columnHeader(page, ratingsCopy.difficulty)).toBeVisible()

    // No column named with the advanced category, as one beneath a difficulty heading would be
    await expect(
      columnHeader(page, categoryDifficulty(messages.competitionCategories.advanced))
    ).toHaveCount(0)
  })
})
