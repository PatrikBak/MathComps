import type { Locator, Page } from '@playwright/test'

import type {
  SeasonCompetitionBrowserResult,
  SeasonCompetitionsGroup,
} from '@/components/features/problems/types/competition-browser-types'
import { URL_PARAMS } from '@/components/features/problems/utils/search-url-serialization'

import { comeBackByLink, locationParam, stepBackToVisitBefore } from './support/address'
import { filtersCopy, openArchive, WIDE_BAR_WINDOW } from './support/archive-filters'
import { BACKEND_ORIGIN, PROBLEMS_PATH } from './support/backend-routes'
import { modalCopy } from './support/competitions'
import { twoFramesLater } from './support/interaction'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The one season the browser holds, a season and a competition the archive's fixture knows. */
const SEASON: SeasonCompetitionsGroup = {
  editionNumber: 67,
  editionLabel: '2017/2018',
  competitions: [{ path: 'tst-d3', labels: ['IMO/MEMO TST', 'Day 3'], problemCount: 8 }],
}

/**
 * Finds the competition browser.
 *
 * @param page - The page the archive is open on.
 *
 * @returns Its title, on screen while the browser is open.
 */
function browserTitleOf(page: Page): Locator {
  // The title in the dialog it names, the dialog itself having no size to be seen by
  return browserOf(page).getByRole('heading')
}

/**
 * Finds the dialog the competition browser is drawn in.
 *
 * @param page - The page the archive is open on.
 *
 * @returns The dialog.
 */
function browserOf(page: Page): Locator {
  // The dialog under the browser's own title
  return page.getByRole('dialog', { name: filtersCopy.competitionsOverview })
}

/**
 * Opens the competition browser from the bar over the problems, returning once the address names it.
 *
 * @param page - The page the archive is open on.
 */
async function openBrowser(page: Page): Promise<void> {
  // The bar's button for it, pressed
  await page.getByRole('button', { name: filtersCopy.competitions, exact: true }).click()

  // The browser, open
  await expect(browserTitleOf(page)).toBeVisible()

  // And named in the address
  await expect.poll(() => locationParam(page, URL_PARAMS.BROWSE_COMPETITIONS)).toBe('true')
}

test.describe('the competition browser', () => {
  test.use({ viewport: WIDE_BAR_WINDOW })

  test.beforeEach(async ({ page }) => {
    // What the browser holds
    await page.route(`${BACKEND_ORIGIN}/problems/competitions-by-season`, (route) =>
      route.fulfill({ json: { seasons: [SEASON] } satisfies SeasonCompetitionBrowserResult })
    )

    // The archive, with nothing open on it
    await openArchive(page)
  })

  test('opens with a link asking for it that brings the reader back, and closes with a step back past it', async ({
    page,
  }) => {
    // A link asking for the browser brings the reader back from elsewhere
    await comeBackByLink(page, `${PROBLEMS_PATH}?${URL_PARAMS.BROWSE_COMPETITIONS}=true`)

    // The browser, open
    await expect(browserTitleOf(page)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Steps back, onto the archive as it was first opened
    await stepBackToVisitBefore(page)
    await expect(page).toHaveURL(PROBLEMS_PATH)

    // With the browser closed
    await expect(browserTitleOf(page)).toBeHidden()
  })

  test('closes with a step back, opens with a step forward, and once the reader closes it stays closed', async ({
    page,
  }) => {
    // The browser, opened
    await openBrowser(page)

    // A step back, which closes it
    await page.goBack()
    await expect(browserTitleOf(page)).toBeHidden()

    // A step forward, which opens it again
    await page.goForward()
    await expect(browserTitleOf(page)).toBeVisible()

    // Closed by its own button, the address naming it no more
    await browserOf(page).getByRole('button', { name: modalCopy.close }).click()
    await expect(browserTitleOf(page)).toBeHidden()
    await expect.poll(() => locationParam(page, URL_PARAMS.BROWSE_COMPETITIONS)).toBeNull()

    // A step back, onto the archive as it was before the browser opened
    await page.goBack()
    await twoFramesLater(page)

    // Which doesn't open it again
    await expect(browserTitleOf(page)).toBeHidden()
  })

  test('closes with a step back while the site is answering nothing', async ({ page }) => {
    // Everything asked of the archive's own address, left without an answer
    await page.route(
      (url) => url.pathname === PROBLEMS_PATH,
      () => {}
    )

    // The browser, opened
    await openBrowser(page)

    // A step back, onto the archive as it was before the browser opened
    await page.goBack()
    await expect(page).toHaveURL(PROBLEMS_PATH)

    // With the browser closed
    await expect(browserTitleOf(page)).toBeHidden()
  })

  test('puts the search for a competition picked in it over its own step', async ({ page }) => {
    // The browser, opened
    await openBrowser(page)

    // Its one competition
    const [competition] = SEASON.competitions

    // The competition, picked
    await browserOf(page).getByRole('button', { name: competition.labels[1] }).click()

    // The search for it, which names its season too
    const search = `${URL_PARAMS.SEASONS}=${SEASON.editionNumber}&${URL_PARAMS.COMPETITIONS}=${competition.path}`

    // The address holding that search, and the browser no more
    await expect(page).toHaveURL(`${PROBLEMS_PATH}?${search}`)

    // The browser closed
    await expect(browserTitleOf(page)).toBeHidden()

    // A step back, onto the archive as it was before the browser opened
    await page.goBack()
    await expect(page).toHaveURL(PROBLEMS_PATH)

    // With the browser still closed
    await expect(browserTitleOf(page)).toBeHidden()
  })
})
