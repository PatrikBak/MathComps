import type { Locator, Page } from '@playwright/test'

import { PROBLEM_CARD_ATTRIBUTE } from '@/components/features/problems/constants/problem-list-attributes'
import type { FilterQuery } from '@/components/features/problems/types/problem-api-types'
import { URL_PARAMS } from '@/components/features/problems/utils/search-url-serialization'
import type { Locale } from '@/i18n/i18n'

import englishMessages from '../messages/en.json'
import slovakMessages from '../messages/sk.json'
import {
  addressOf,
  comeBackByLink,
  ELSEWHERE_PATH,
  followLink,
  locationParam,
  stepBackToVisitBefore,
} from './support/address'
import { filtersCopy, KEPT_FILTER, SHORT_WINDOW } from './support/archive-filters'
import { PROBLEMS_PATH } from './support/backend-routes'
import { QUIET_MS } from './support/facets'
import { headerSignInLink, switchLanguage, twoFramesLater } from './support/interaction'
import { searchAnswerWithFullPage, stubSearchRule } from './support/problem-actions'
import { endSessionInPlace, loginPromptFor, signInTestUser } from './support/session'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'
import { recordNotices, recordPaintedPlaces } from './support/watchers'

/** How far down the list the reader leaves it, in pixels: past its top, and within the shortest list drawn here. */
const LEFT_AT_PX = 120

/** The archive's address with {@link KEPT_FILTER} on. */
const SEARCHED_PATH = `${PROBLEMS_PATH}?${KEPT_FILTER.param}`

/** A search of the archive other than {@link KEPT_FILTER}'s. */
const OTHER_SEARCH = 'chameleon'

/** The archive's path in Slovak. */
const SLOVAK_PATH = '/sk/ulohy'

/** What the search box is labelled, in each language a test reads it in. */
const SEARCH_LABELS = {
  en: englishMessages.problems.filters.search.label,
  sk: slovakMessages.problems.filters.search.label,
} as const satisfies Partial<Record<Locale, string>>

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
 * The box the archive's search is typed into.
 *
 * @param page - The page.
 * @param locale - The language the page reads in.
 *
 * @returns The box on screen.
 */
function searchBox(page: Page, locale: keyof typeof SEARCH_LABELS = 'en'): Locator {
  // Found by its label
  return page.getByRole('textbox', { name: SEARCH_LABELS[locale] })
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

/**
 * Waits until the list on screen stands at its top.
 *
 * @param page - The page.
 */
async function expectListAtTop(page: Page): Promise<void> {
  // Its cards drawn, from the first one
  await expectCards(page)
  await expect(problemList(page)).toHaveJSProperty('scrollTop', 0, { timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Signs a reader in, leaves the archive with their favorites on, ends their session elsewhere and brings them back,
 * waiting until the archive has taken favorites off again.
 *
 * @param page - The page.
 * @param notices - Every notice shown so far.
 * @param comeBack - Brings the reader back to the archive.
 *
 * @returns The notices their return raised.
 */
async function noticesOnReturn(
  page: Page,
  notices: () => string[],
  comeBack: () => Promise<unknown>
): Promise<string[]> {
  // A session of this visit's own, on a page where Clerk's client runs
  await page.goto('/')
  await signInTestUser(page)

  // Their favorites, searched
  await openLongArchive(page, `${SEARCHED_PATH}&${URL_PARAMS.FAVORITES_ONLY}=true`)

  // The session ends while they are elsewhere
  await followLink(page, ELSEWHERE_PATH)
  await endSessionInPlace(page)
  await expect(headerSignInLink(page)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

  // How many notices came before their return
  const shownBefore = notices().length

  // Back on the archive
  await comeBack()

  // Their search still on, and favorites off the address
  await expect(searchBox(page)).toHaveValue(KEPT_FILTER.value, { timeout: SETTLE_TIMEOUT_MS })
  await expect.poll(() => addressOf(page), { timeout: SETTLE_TIMEOUT_MS }).toBe(SEARCHED_PATH)

  // Let every notice their return raised reach the screen
  await page.waitForTimeout(QUIET_MS)

  // The notices since
  return notices().slice(shownBefore)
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

  test('finds the filters and the card view as left by a bare link, the address naming them again', async ({
    page,
  }) => {
    // The archive, searched and drawn compact
    const compactPath = `${SEARCHED_PATH}&${URL_PARAMS.CARD_VIEW}=compact`
    const searches = await openLongArchive(page, compactPath)

    // Scrolled
    await scrollList(page)

    // How many searches that took
    const sentBefore = searches().length

    // A bare link brings the reader back from elsewhere, to the place they left
    await expectPlaceKept(page, () => comeBackByLink(page, PROBLEMS_PATH))

    // The search still in its box
    await expect(searchBox(page)).toHaveValue(KEPT_FILTER.value)

    // The address as they left it
    await expect.poll(() => addressOf(page)).toBe(compactPath)

    // And nothing searched for on the way
    expect(searches()).toHaveLength(sentBefore)
  })

  test('answers a search typed over the filters it brought back, from the top of its list', async ({
    page,
  }) => {
    // The archive, searched and scrolled
    const searches = await openLongArchive(page, SEARCHED_PATH)
    await scrollList(page)

    // Back on it by a bare link, as it was left
    await expectPlaceKept(page, () => comeBackByLink(page, PROBLEMS_PATH))

    // Another search typed over the one brought back
    await searchBox(page).fill(OTHER_SEARCH)

    // Searched for
    await expect
      .poll(() => searches().at(-1)?.parameters.searchText, { timeout: SETTLE_TIMEOUT_MS })
      .toBe(OTHER_SEARCH)

    // The list from its top
    await expectListAtTop(page)
  })

  test('takes the search of a link over the one the reader left, from the top of its list', async ({
    page,
  }) => {
    // The archive, searched and scrolled
    await openLongArchive(page, SEARCHED_PATH)
    await scrollList(page)

    // A link with another search brings the reader back from elsewhere
    await comeBackByLink(page, `${PROBLEMS_PATH}?${KEPT_FILTER.key}=${OTHER_SEARCH}`)

    // The link's search in the box
    await expect(searchBox(page)).toHaveValue(OTHER_SEARCH, { timeout: SETTLE_TIMEOUT_MS })

    // The list from its top
    await expectListAtTop(page)

    // And the address still the link's
    expect(await locationParam(page, KEPT_FILTER.key)).toBe(OTHER_SEARCH)
  })

  test('steps back to an earlier visit without filters, from the top of its list', async ({
    page,
  }) => {
    // The archive, no filter on
    await openLongArchive(page, PROBLEMS_PATH)

    // A link with a search brings the reader back from elsewhere, and they scroll what it finds
    await comeBackByLink(page, SEARCHED_PATH)
    await expect(searchBox(page)).toHaveValue(KEPT_FILTER.value, { timeout: SETTLE_TIMEOUT_MS })
    await scrollList(page)

    // Two steps back, onto the visit with no filter
    await stepBackToVisitBefore(page)

    // No search in the box
    await expect(searchBox(page)).toHaveValue('', { timeout: SETTLE_TIMEOUT_MS })

    // The list from its top
    await expectListAtTop(page)

    // And none on the address
    expect(await locationParam(page, KEPT_FILTER.key)).toBeNull()
  })

  test('drops the filters for a bare link followed on the archive itself', async ({ page }) => {
    // The archive, searched
    await openLongArchive(page, SEARCHED_PATH)

    // The menu's link to it, followed from there
    await followLink(page, PROBLEMS_PATH)

    // No search in the box
    await expect(searchBox(page)).toHaveValue('', { timeout: SETTLE_TIMEOUT_MS })

    // And none on the address
    expect(await locationParam(page, KEPT_FILTER.key)).toBeNull()
  })

  test('asks to sign in for favorites as often by a bare link as by Back, once the session ended elsewhere', async ({
    page,
  }) => {
    // Everything the reader is told from here
    const notices = await recordNotices(page)

    // What a step back tells them
    const toldByBack = await noticesOnReturn(page, notices, () => page.goBack())

    // What a bare link tells them
    const toldByLink = await noticesOnReturn(page, notices, () => followLink(page, PROBLEMS_PATH))

    // The offer to sign in, by Back
    expect(toldByBack).toContain(loginPromptFor(filtersCopy.viewFavoritesAuthReason))

    // And the same by the link
    expect(toldByLink).toEqual(toldByBack)
  })

  test('leaves filters reset in one language off in the other', async ({ page }) => {
    // The archive in Slovak, searched
    await openLongArchive(page, `${SLOVAK_PATH}?${KEPT_FILTER.param}`)
    await expect(searchBox(page, 'sk')).toHaveValue(KEPT_FILTER.value)

    // The same in English
    await followLink(page, SEARCHED_PATH)
    await expect(searchBox(page)).toHaveValue(KEPT_FILTER.value, { timeout: SETTLE_TIMEOUT_MS })

    // The search dropped there
    await page.getByRole('button', { name: englishMessages.problems.filters.resetFilters }).click()
    await expect.poll(() => locationParam(page, KEPT_FILTER.key)).toBeNull()

    // Slovak again, on the page Next kept with the search on
    await switchLanguage(page, 'sk')

    // No search in its box
    await expectCards(page)
    await expect(searchBox(page, 'sk')).toHaveValue('', { timeout: SETTLE_TIMEOUT_MS })

    // And none on the address
    expect(await locationParam(page, KEPT_FILTER.key)).toBeNull()
  })
})
