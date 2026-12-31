import type { Locator, Page } from '@playwright/test'

import { PROBLEM_CARD_ATTRIBUTE } from '@/components/features/problems/constants/problem-list-attributes'
import type { FilterQuery } from '@/components/features/problems/types/problem-api-types'

import { comeBackByLink, ELSEWHERE_PATH, followLink } from './support/address'
import { SHORT_WINDOW } from './support/archive-filters'
import { PROBLEMS_PATH } from './support/backend-routes'
import { twoFramesLater } from './support/interaction'
import { searchAnswerWithFullPage, stubSearchRule } from './support/problem-actions'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'
import { recordPaintedPlaces } from './support/watchers'

/** How far down the list the reader leaves it, in pixels: past its top, and within the shortest list drawn here. */
const LEFT_AT_PX = 120

/**
 * The list of problems on screen. A page Next keeps out of sight holds a list of its own, which is left out.
 *
 * @param page - The page.
 *
 * @returns The element the list scrolls in.
 */
function problemList(page: Page): Locator {
  // The scroller react-virtuoso draws the list in, on whichever page is on screen
  return page.locator('[data-virtuoso-scroller="true"]').filter({ visible: true })
}

/**
 * Opens the archive on a page of problems long enough to scroll, whatever the search, and waits until it is drawn.
 *
 * @param page - The page.
 * @param address - Where to open it, its path and query.
 *
 * @returns Every search sent so far.
 */
async function openLongArchive(page: Page, address: string): Promise<() => FilterQuery[]> {
  // The same page of problems for every search
  const searches = await stubSearchRule(page, () => searchAnswerWithFullPage())

  // The archive, opened
  await page.goto(address)

  // Settled once its first card is drawn
  await expectCards(page)

  // The searches it sends
  return searches
}

/**
 * Waits until the archive on screen draws its cards.
 *
 * @param page - The page.
 */
async function expectCards(page: Page): Promise<void> {
  // The first card on screen
  const firstCard = page
    .locator(PROBLEM_CARD_ATTRIBUTE.anySelector)
    .filter({ visible: true })
    .first()

  // Drawn
  await expect(firstCard).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Scrolls the list on screen to {@link LEFT_AT_PX}.
 *
 * @param page - The page.
 */
async function scrollList(page: Page): Promise<void> {
  // Scrolled there
  await problemList(page).evaluate((list, top) => list.scrollTo({ top }), LEFT_AT_PX)

  // And standing there once the list has drawn what came into view
  await twoFramesLater(page)
  await expect(problemList(page)).toHaveJSProperty('scrollTop', LEFT_AT_PX)
}

/**
 * Checks that the reader finds the list where they left it, painted nowhere else on the way.
 *
 * @param page - The page.
 * @param comeBack - Takes the reader off the archive and brings them back.
 */
async function expectPlaceKept(page: Page, comeBack: () => Promise<void>): Promise<void> {
  // Every place the list is painted at from now on, the list being the same element once the reader is back
  const places = await recordPaintedPlaces(problemList(page))

  // Off the archive, and back
  await comeBack()

  // On the archive again, with whatever its return set off painted
  await expectCards(page)
  await twoFramesLater(page)

  // Where the reader left it, and nowhere else
  expect(await places()).toEqual([LEFT_AT_PX])
}

test.describe('coming back to the problem archive', () => {
  test.use({ viewport: SHORT_WINDOW })

  test('finds the list where the reader left it, by Back and by a bare link', async ({ page }) => {
    // The archive, scrolled
    await openLongArchive(page, PROBLEMS_PATH)
    await scrollList(page)

    // Off to another page, and a step back
    await expectPlaceKept(page, async () => {
      await followLink(page, ELSEWHERE_PATH)
      await page.goBack()
    })

    // Off to it again, and a bare link back
    await expectPlaceKept(page, () => comeBackByLink(page, PROBLEMS_PATH))
  })
})
