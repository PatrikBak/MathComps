import type { Locator, Page, Response } from '@playwright/test'

import { PROBLEM_CARD_ATTRIBUTE } from '@/components/features/problems/constants/problem-list-attributes'
import type {
  FilterParameters,
  FilterQuery,
} from '@/components/features/problems/types/problem-api-types'
import { URL_PARAMS } from '@/components/features/problems/utils/search-url-serialization'
import { FACET_ROW_ATTRIBUTE } from '@/components/shared/components/facets/hooks/use-facet-row-navigation'

import messages from '../../messages/en.json'
import { PROBLEMS_PATH, SEARCH_PATH, stubProblemSearch } from './backend-routes'
import { expect, SETTLE_TIMEOUT_MS } from './test'

/**
 * The copy the assertions match on, taken from the app's own English messages: what each of them
 * means is that a particular message is on screen, not that a particular sentence is.
 */
const { problems: problemsCopy, auth: authCopy, ui: uiCopy } = messages

/** The copy the filter controls read under. */
export const filtersCopy = problemsCopy.filters

/** The copy a filter that could not be honoured is explained with. */
export const errorsCopy = problemsCopy.errors

/** The copy an offer to sign in reads under. */
export const signInCopy = authCopy

/** The copy every facet control reads under, whichever facet it belongs to. */
export const facetsCopy = uiCopy.filters

/** A window short enough that the archive's facets open their panels above their triggers, over their headings. */
export const SHORT_WINDOW = { width: 1280, height: 720 }

/** A window tall enough that a facet near the top of the archive's filters opens its panel below its trigger. */
export const TALL_WINDOW = { width: 1280, height: 1000 }

/** A window wide enough that the bar over the archive's problems has room for every action beside the filters. */
export const WIDE_BAR_WINDOW = { width: 1440, height: 900 }

/**
 * A window so narrow that the bar over the archive's problems leaves every action but the reset to its overflow menu.
 */
export const NARROW_BAR_WINDOW = { width: 320, height: 700 }

/**
 * The key {@link KEPT_FILTER} is written under, taken from the library's own spelling of it. A
 * literal here would go on asserting about a parameter nothing writes the day that spelling changes,
 * and the specs would keep passing while covering nothing.
 */
const KEY = URL_PARAMS.SEARCH_TEXT

/** What {@link KEPT_FILTER} is set to. */
const VALUE = 'inequality'

/**
 * A search of the reader's own, riding alongside every filter that turns out not to hold.
 *
 * It is the whole point of most of what these specs assert: losing a filter a reader may not have
 * is no reason to lose the ones they may, and a reader left to rebuild their search by hand has
 * been charged for somebody else's problem. It carries its own three readings because a test needs
 * all of them, and deriving the URL half rather than writing it twice is what keeps them agreeing.
 */
export const KEPT_FILTER = {
  /** The key to read it back under. */
  key: KEY,
  /** The value to hold the reading against. */
  value: VALUE,
  /** The pair as a URL asks for them. */
  param: `${KEY}=${VALUE}`,
}

/**
 * Waits for the archive's answer to one search the page sends. Start it before whatever sends the search, since an
 * answer that arrives first is never seen.
 *
 * @param page - The page searching.
 * @param isAwaited - Whether a search is the one waited for, read off what it asked for.
 *
 * @returns The answer, once it arrives.
 */
export function searchAnswered(
  page: Page,
  isAwaited: (parameters: FilterParameters) => boolean
): Promise<Response> {
  // The search the predicate picks out, answered
  return page.waitForResponse(
    (response) =>
      response.url().endsWith(SEARCH_PATH) &&
      isAwaited((response.request().postDataJSON() as FilterQuery).parameters)
  )
}

declare global {
  interface Window {
    /** Hands one reading of a facet tree over to the test run. */
    reportTreeReading: (reading: string) => void
    /** Whether this document's tree is already being read. */
    isWatchingTree?: boolean
  }
}

/**
 * Reads the facet tree on every frame the browser paints, handing over each reading that differs
 * from the one before it.
 *
 * A row states its own count in the name it is given to anyone reading the page aloud, so the names
 * of the rows on show are the counts as the reader has them. Written to be installed twice over a
 * page's life, it refuses to watch a document it is already watching: two watchers would hand the
 * same reading over twice, and each would then read as a count that moved and came back.
 *
 * @param rowSelector - The selector matching every row of a facet, handed in since this runs in the page.
 */
function watchTree(rowSelector: string): void {
  // This document is already accounted for
  if (window.isWatchingTree) return

  // From here it is being watched
  window.isWatchingTree = true

  // The reading handed over last, which is what makes the next one worth handing over
  let previous = ''

  // A function which reads the rows as they stand and hands over anything that has moved
  const readTree = () => {
    // Every row on show, each named as it is read aloud, which is name and count together
    const reading = [...document.querySelectorAll(rowSelector)]
      .map((row) => row.getAttribute('aria-label'))
      .join(', ')

    // A shut facet draws no rows, which is no reading of the counts rather than a reading of none
    if (reading !== '' && reading !== previous) {
      // Hand it over, once
      previous = reading
      window.reportTreeReading(reading)
    }

    // Read them again on the next frame, since a reading nobody painted is one nobody could see
    requestAnimationFrame(readTree)
  }

  // Take the first reading now, rather than a frame into the future
  readTree()
}

/**
 * Records every reading the facet tree's counts take, for as long as the test runs.
 *
 * The counts a facet shows are answers to a search, so a wrong one lives exactly as long as the
 * search that would replace it: looking at them once they have settled cannot tell a count that held
 * still from one that moved and moved back. Watching them frame by frame answers whether they ever
 * took a second value, which is the whole of what an invariant like this can be held to.
 *
 * @param page - The page to watch.
 *
 * @returns Every reading taken so far, oldest first.
 */
export async function recordTreeReadings(page: Page): Promise<() => string[]> {
  // Every reading the counts took, in the order they took it
  const readings: string[] = []

  // The channel the page hands each reading back through
  await page.exposeFunction('reportTreeReading', (reading: string) => {
    readings.push(reading)
  })

  // Every document from the next one on, since the counts are drawn long before a test can look
  await page.addInitScript(watchTree, FACET_ROW_ATTRIBUTE.anySelector)

  // And the document already open, so that calling this after a page has loaded records that page
  await page.evaluate(watchTree, FACET_ROW_ATTRIBUTE.anySelector)

  // Hand back a snapshot on each read, so a list cannot grow underneath an assertion mid-check
  return () => [...readings]
}

/**
 * Finds the trigger of the overflow menu of the bar over the archive's problems, which a folded card's own overflow
 * menu shares its name with.
 *
 * @param page - The page showing the archive.
 *
 * @returns The bar's trigger alone.
 */
export function barOverflowTrigger(page: Page): Locator {
  // The bar's actions, holding the row that ends in the reset, and the menu beside it
  const barActions = page.getByRole('button', { name: filtersCopy.resetFilters }).locator('../..')

  // The menu's trigger among them
  return barActions.getByRole('button', { name: problemsCopy.moreActions })
}

/**
 * Opens the sidebar dropdown that picks which body of problems the library is showing, and waits until its panel is
 * drawn.
 *
 * @param page - The page to open it on.
 * @param currentLabel - What the library is narrowed to now, which is what the trigger reads under.
 *
 * @returns The dropdown's panel.
 */
export async function openListsMenu(page: Page, currentLabel: string): Promise<Locator> {
  // The trigger names whatever is showing, and lives in the sidebar rather than in the panel it opens
  await page.getByRole('complementary').getByRole('button', { name: currentLabel }).click()

  // The dropdown's panel
  const panel = page.getByRole('dialog')

  // Settled once the panel is on screen
  await expect(panel).toBeVisible()

  // The open panel
  return panel
}

/**
 * Opens the archive, its page of problems served by the fixture, and waits until its first card is drawn.
 *
 * @param page - The page to open the archive on.
 */
export async function openArchive(page: Page): Promise<void> {
  // Every search answered with the fixture's page of problems, none refused
  await stubProblemSearch(page, () => null)

  // Open the archive
  await page.goto(PROBLEMS_PATH)

  // Settled once its first card is drawn
  await expect(page.locator(PROBLEM_CARD_ATTRIBUTE.anySelector).first()).toBeVisible({
    timeout: SETTLE_TIMEOUT_MS,
  })
}
