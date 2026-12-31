import type { Locator, Page, ViewportSize } from '@playwright/test'

import {
  RESULTS_PARAM,
  ROUND_PARAM,
} from '@/components/features/hosted-competitions/services/hosted-competition-routes'

import { comeBackByLink, locationParam, stepBackToVisitBefore } from './support/address'
import { gateReads } from './support/answer-gate'
import { BACKEND_ORIGIN } from './support/backend-routes'
import { areaCopy, LIST_PATH, roundBlockOf, showRound } from './support/competitions'
import {
  EARLIER_ROUND_SLUGS,
  type HostedBackendOptions,
  installHostedBackend,
} from './support/hosted-backend'
import {
  distanceFromHeader,
  furthestScroll,
  scrollWindowTo,
  twoFramesLater,
  windowScroll,
} from './support/interaction'
import {
  blocksIn,
  onlyDrawn,
  openRoundsIn,
  ROUNDS_TAKING_ENTRIES,
  rowOf,
  slugsOf,
} from './support/round-list'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** A finished round a link names. */
const LINKED_ROUND = 'closed-special'

/** The competition of that round, whose results the link names too. */
const LINKED_COMPETITION = 'closed-special-set'

/** Another finished round a link names. */
const OTHER_LINKED_ROUND = 'past-52'

// The last round in the list of the earlier school year, on any date
const [LAST_ROUND] = EARLIER_ROUND_SLUGS

/**
 * A server holding an earlier school year of finished rounds, whose stats draw a sentence over the rounds and a line
 * in each.
 */
const EARLIER_YEAR_BACKEND: HostedBackendOptions = {
  hasEarlierSchoolYear: true,
  stats: { students: 16, solutions: 108, groupsBeingMarked: EARLIER_ROUND_SLUGS },
}

/** A window short enough for the page to scroll. */
const SHORT_WINDOW: ViewportSize = { width: 900, height: 700 }

/** A window taller than the page, so nothing on it is out of view. */
const TALL_WINDOW: ViewportSize = { width: 900, height: 2000 }

/** The windows a linked round has to land in: the narrowest phone, and one taller than the page. */
const LANDING_WINDOWS: ViewportSize[] = [{ width: 320, height: 700 }, TALL_WINDOW]

/** How far, in pixels, a round may stand from the header's bottom edge and still count as right under it. */
const LANDING_SLACK_PX = 1

/** How far down the page a reader scrolls by themselves, in pixels, short of where any round lands. */
const READER_SCROLL_PX = 100

/**
 * The address of a link to one round.
 *
 * @param roundSlug - The round's slug.
 *
 * @returns The path and the query.
 */
function linkTo(roundSlug: string): string {
  // The list, naming the round
  return `${LIST_PATH}?${ROUND_PARAM}=${roundSlug}`
}

/**
 * Finds the results of a competition.
 *
 * @param page - The page the list is open on.
 *
 * @returns Their title, on screen while the results are open.
 */
function resultsOf(page: Page): Locator {
  // The title in the dialog it names, the dialog itself having no size to be seen by
  return page.getByRole('dialog', { name: areaCopy.resultsView.title }).getByRole('heading')
}

/**
 * Waits until a round is open in the list.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 */
async function expectOpen(page: Page, roundSlug: string): Promise<void> {
  // The round's row says so, once the list has drawn it
  await expect(rowOf(page, roundSlug)).toHaveAttribute('aria-expanded', 'true', {
    timeout: SETTLE_TIMEOUT_MS,
  })
}

/**
 * Checks that the open rounds of the list are the ones taking entries and some others, and no more.
 *
 * @param page - The page the list is open on.
 * @param others - The slugs of the others, in the order the list draws them.
 */
async function expectOnlyOpenBesideEntries(page: Page, others: string[]): Promise<void> {
  // Every round drawn
  const drawn = await slugsOf(blocksIn(page))

  // The open ones among them
  expect(await openRoundsIn(page)).toEqual(onlyDrawn([...ROUNDS_TAKING_ENTRIES, ...others], drawn))
}

/**
 * Waits until a round stands right under the header.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 */
async function expectLanded(page: Page, roundSlug: string): Promise<void> {
  // The round's top at the header's bottom edge, to within rounding, once the list has drawn it
  await expect
    .poll(() => distanceFromHeader(roundBlockOf(page, roundSlug)), { timeout: SETTLE_TIMEOUT_MS })
    .toBeLessThanOrEqual(LANDING_SLACK_PX)
}

/**
 * Opens the list on the fake from a link naming {@link LINKED_ROUND} and the results of its competition.
 *
 * @param page - The page.
 */
async function openListOnResults(page: Page): Promise<void> {
  // The competitions surface, read without a session
  await installHostedBackend(page, 'first-entry')

  // The link, followed from outside the site
  await page.goto(`${linkTo(LINKED_ROUND)}&${RESULTS_PARAM}=${LINKED_COMPETITION}`)

  // Once the results are up
  await expect(resultsOf(page)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Opens the list on {@link EARLIER_YEAR_BACKEND} and stops where it is drawn while the stats of the finished rounds are
 * still on their way.
 *
 * @param page - The page.
 * @param viewport - The size of the window.
 * @param address - The address to open, its path and query.
 *
 * @returns A function which lets the stats through and waits until the page has settled with them drawn. The list has
 * to be showing the earlier school year by then.
 */
async function openBeforeStats(
  page: Page,
  viewport: ViewportSize,
  address: string
): Promise<() => Promise<void>> {
  // The competitions surface, read without a session
  await installHostedBackend(page, 'first-entry', EARLIER_YEAR_BACKEND)

  // The stats, held back
  const gate = await gateReads(page, `${BACKEND_ORIGIN}/competitions/stats`)
  const letThrough = gate.hold()

  // The window, at the size asked for
  await page.setViewportSize(viewport)

  // The address, opened
  await page.goto(address)

  // Once the list has drawn its rounds
  const firstBlock = blocksIn(page).first()
  await expect(firstBlock).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

  // A function which lets the stats through and waits for the page to settle
  const release = async () => {
    // The stats, let through
    letThrough()

    // Once a round reads what they say about it
    await expect(firstBlock).toContainText(areaCopy.resultsPending)

    // And the page has done whatever it does about that
    await twoFramesLater(page)
  }

  // The way to let the stats through
  return release
}

test.describe('where a link to a round lands', () => {
  // One test per window
  for (const viewport of LANDING_WINDOWS) {
    test(`has the last round of the list at the top of a ${viewport.width} by ${viewport.height} px window`, async ({
      page,
    }) => {
      // A link to the last round of its year, its list drawn and its stats still on their way
      const release = await openBeforeStats(page, viewport, linkTo(LAST_ROUND))

      // The round comes to rest right under the header, without waiting for the stats
      await expectLanded(page, LAST_ROUND)

      // The stats, drawn above the round and in it
      await release()

      // The round is still there
      expect(await distanceFromHeader(roundBlockOf(page, LAST_ROUND))).toBeLessThanOrEqual(
        LANDING_SLACK_PX
      )

      // And the page is no longer than that takes
      expect((await furthestScroll(page)) - (await windowScroll(page))).toBeLessThanOrEqual(
        LANDING_SLACK_PX
      )
    })
  }

  test('has the round at the top of the window once the results the link names too are closed', async ({
    page,
  }) => {
    // The list on the fake, opened on a link to a finished round and its results
    await openListOnResults(page)

    // The results, closed from the keyboard
    await page.keyboard.press('Escape')
    await expect(resultsOf(page)).toHaveCount(0)

    // The round, right under the header
    await expectLanded(page, LINKED_ROUND)
  })

  test('has the round at the top of the window every time the link is followed', async ({
    page,
  }) => {
    // The competitions surface, read without a session
    await installHostedBackend(page, 'first-entry', EARLIER_YEAR_BACKEND)
    await page.setViewportSize(SHORT_WINDOW)

    // A link to the last round of its year, which lands it at the top
    await page.goto(linkTo(LAST_ROUND))
    await expectLanded(page, LAST_ROUND)

    // The same link brings the reader back from elsewhere
    await comeBackByLink(page, linkTo(LAST_ROUND))

    // The round, at the top again
    await expectLanded(page, LAST_ROUND)
  })

  test('leaves the page where the reader scrolled to while the stats of the finished rounds were on their way', async ({
    page,
  }) => {
    // A link to the last round of its year, its list drawn and its stats still on their way
    const release = await openBeforeStats(page, SHORT_WINDOW, linkTo(LAST_ROUND))

    // The reader, a little way down the page
    await scrollWindowTo(page, READER_SCROLL_PX)

    // The stats, drawn
    await release()

    // The page is where the reader left it
    expect(await windowScroll(page)).toBe(READER_SCROLL_PX)
  })

  test('leaves the page at its top when a bare link brings the reader back before the stats', async ({
    page,
  }) => {
    // A link to the last round of its year, which lands it at the top with the stats still on their way
    const release = await openBeforeStats(page, SHORT_WINDOW, linkTo(LAST_ROUND))
    await expectLanded(page, LAST_ROUND)

    // A link naming nothing brings the reader back from elsewhere
    await comeBackByLink(page, LIST_PATH)

    // The stats, drawn
    await release()

    // The page is at its top, where any link starts it
    expect(await windowScroll(page)).toBe(0)
  })

  test('leaves the page where it stands when the reader opened a round before the stats', async ({
    page,
  }) => {
    // The list with nothing named, its stats still on their way
    const release = await openBeforeStats(page, TALL_WINDOW, LIST_PATH)

    // The reader opens the last round of the earlier school year, which goes on the address
    await showRound(page, LAST_ROUND)

    // The stats, drawn
    await release()

    // The page hasn't moved
    expect(await windowScroll(page)).toBe(0)
  })
})

test.describe('a second link to a round', () => {
  test('shows what it names as a first one would, with nothing left open from before', async ({
    page,
  }) => {
    // The list on the fake, opened on a link to a finished round and its results
    await openListOnResults(page)

    // With the results still open, a link to another finished round brings the reader back from elsewhere
    await comeBackByLink(page, linkTo(OTHER_LINKED_ROUND))

    // The other round, open beside the rounds taking entries, and no others
    await expectOpen(page, OTHER_LINKED_ROUND)
    await expectOnlyOpenBesideEntries(page, [OTHER_LINKED_ROUND])

    // The first link's results gone
    await expect(resultsOf(page)).toHaveCount(0)

    // And the address naming the other round alone
    expect(await locationParam(page, ROUND_PARAM)).toBe(OTHER_LINKED_ROUND)
    expect(await locationParam(page, RESULTS_PARAM)).toBeNull()
  })

  test('steps back to what the first one named', async ({ page }) => {
    // The list on the fake, opened on a link to a finished round and its results
    await openListOnResults(page)

    // A link to another finished round brings the reader back from elsewhere
    await comeBackByLink(page, linkTo(OTHER_LINKED_ROUND))
    await expectOpen(page, OTHER_LINKED_ROUND)

    // Steps back, onto the first link
    await stepBackToVisitBefore(page)

    // Its results, open again
    await expect(resultsOf(page)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Over its round, open beside what the reader left open
    await expectOnlyOpenBesideEntries(page, [LINKED_ROUND, OTHER_LINKED_ROUND])
  })

  test('steps back out of the earlier school year it led to', async ({ page }) => {
    // The list on the fake, opened on a link to a finished round
    await installHostedBackend(page, 'first-entry', { hasEarlierSchoolYear: true })
    await page.goto(linkTo(LINKED_ROUND))
    await expectOpen(page, LINKED_ROUND)

    // A link to a round of the earlier school year brings the reader back from elsewhere
    await comeBackByLink(page, linkTo(LAST_ROUND))
    await expectOpen(page, LAST_ROUND)

    // Steps back, onto the first link
    await stepBackToVisitBefore(page)

    // Its round, open beside the rounds taking entries, and no others
    await expectOpen(page, LINKED_ROUND)
    await expectOnlyOpenBesideEntries(page, [LINKED_ROUND])
  })
})
