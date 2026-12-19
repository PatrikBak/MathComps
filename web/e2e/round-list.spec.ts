import type { Locator, Page } from '@playwright/test'

import { ROUND_ATTRIBUTE } from '@/components/features/hosted-competitions/constants/round-list-attributes'

import { areaCopy, LIST_PATH, roundBlockOf } from './support/competitions'
import {
  EARLIER_ROUND_SLUGS,
  type HostedBackendOptions,
  installHostedBackend,
} from './support/hosted-backend'
import { twoFramesLater } from './support/interaction'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The rounds the fake lays out that take entries or are still to come, in the order they open. */
const SCHEDULED_ROUNDS = ['open', 'open-special', 'preparation', 'upcoming']

/** The rounds the fake lays out that are over, the newest first. */
const FINISHED_ROUNDS = ['past-21', 'closed-special', 'past-52', 'past-83', 'past-114']

/** The rounds of the fake that take entries now, which the list starts open. */
const ROUNDS_TAKING_ENTRIES = ['open', 'open-special']

/** The widths the list has to hold still at: the narrowest phone, and a width past the phone layout. */
const WIDTHS = [320, 900]

/** The decimals a position is compared to, none, so positions within half a pixel of each other agree. */
const POSITION_DECIMALS = 0

/**
 * Finds the button that opens and folds one round.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 *
 * @returns The round's row.
 */
function rowOf(page: Page, roundSlug: string): Locator {
  // The one button in the round's block that says whether the round is open
  return roundBlockOf(page, roundSlug).locator('button[aria-expanded]').first()
}

/**
 * Finds every round's block in a part of the page.
 *
 * @param within - The page, or the one part of it to look in.
 *
 * @returns The blocks, in the order they are drawn.
 */
function blocksIn(within: Page | Locator): Locator {
  // Every element carrying a round's slug
  return within.locator(ROUND_ATTRIBUTE.anySelector)
}

/**
 * Reads the slugs of the rounds whose blocks a locator matches.
 *
 * @param blocks - The blocks.
 *
 * @returns Their slugs, in the order the blocks are drawn.
 */
async function slugsOf(blocks: Locator): Promise<string[]> {
  // Each block, read for the slug it carries
  return await blocks.evaluateAll(
    (elements, name) => elements.map((element) => element.getAttribute(name) ?? ''),
    ROUND_ATTRIBUTE.name
  )
}

/**
 * Reads where every round's row sits in the window.
 *
 * @param page - The page the list is open on.
 *
 * @returns The top edge of each row, in the order the rows are drawn.
 */
async function rowTops(page: Page): Promise<number[]> {
  // Every row, measured in the window
  return await blocksIn(page)
    .locator('button[aria-expanded]')
    .evaluateAll((rows) => rows.map((row) => row.getBoundingClientRect().top))
}

/**
 * Presses a round's row and waits until the round has opened or folded on screen.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 */
async function pressRow(page: Page, roundSlug: string): Promise<void> {
  // The round's row, and whether it is open before the press
  const row = rowOf(page, roundSlug)
  const wasOpen = (await row.getAttribute('aria-expanded')) === 'true'

  // Pressed
  await row.click()

  // Once the round reads as the other of open and folded
  await expect(row).toHaveAttribute('aria-expanded', String(!wasOpen))

  // And the page has done whatever it does about that
  await twoFramesLater(page)
}

/**
 * Brings a round's row to the middle of the window, where the rounds above it and below it are both on screen.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 */
async function centreRow(page: Page, roundSlug: string): Promise<void> {
  // The row, scrolled to at once, since the site otherwise scrolls smoothly
  await rowOf(page, roundSlug).evaluate((row) =>
    row.scrollIntoView({ block: 'center', behavior: 'instant' })
  )

  // Once the page has settled there
  await twoFramesLater(page)
}

/**
 * Opens the list on the fake and waits for its rounds.
 *
 * @param page - The page.
 * @param width - The width of the window, in pixels.
 * @param backend - What to vary about the fake backend the list reads.
 */
async function openList(
  page: Page,
  width: number,
  backend: HostedBackendOptions = {}
): Promise<void> {
  // The competitions surface, read without a session
  await installHostedBackend(page, 'first-entry', backend)

  // A window short enough for the list to scroll, at the width asked for
  await page.setViewportSize({ width, height: 700 })

  // Open the list
  await page.goto(LIST_PATH)

  // Once the list has drawn its rounds
  await expect(blocksIn(page).first()).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Finds the first round that is folded.
 *
 * @param page - The page the list is open on.
 *
 * @returns The round's slug.
 */
async function firstFoldedRound(page: Page): Promise<string> {
  // The first block whose row says the round is folded
  const folded = page.locator(`${ROUND_ATTRIBUTE.anySelector}:has(button[aria-expanded="false"])`)

  // Its slug
  const [slug] = await slugsOf(folded.first())

  // The round
  return slug
}

/**
 * Finds the button that opens the menu of school years.
 *
 * @param page - The page the list is open on.
 *
 * @returns The button, which reads the year the list shows.
 */
function yearMenuOf(page: Page): Locator {
  // The one button whose name starts with the menu's own
  return page.getByRole('button', { name: areaCopy.schoolYear })
}

/**
 * Opens the menu of school years and finds what it lists.
 *
 * @param page - The page the list is open on.
 *
 * @returns The years the menu offers, the newest first.
 */
async function openYearMenu(page: Page): Promise<Locator> {
  // The menu, opened
  await yearMenuOf(page).click()

  // The years in it, once it has drawn them
  const years = page.getByRole('menuitemcheckbox')
  await expect(years.first()).toBeVisible()

  // Every year on offer
  return years
}

/**
 * Reads the slugs of the rounds that are open.
 *
 * @param page - The page the list is open on.
 *
 * @returns Their slugs, in the order the blocks are drawn.
 */
function openRoundsIn(page: Page): Promise<string[]> {
  // The blocks whose row says its round is open
  return slugsOf(blocksIn(page).filter({ has: page.locator('button[aria-expanded="true"]') }))
}

/**
 * Keeps only the rounds that are drawn, so an expectation written for the whole fake still holds on a date
 * which puts some of its rounds in another school year.
 *
 * @param expected - The rounds in the order they are expected.
 * @param drawn - The rounds actually drawn.
 *
 * @returns The expected rounds that are drawn, in the expected order.
 */
function onlyDrawn(expected: string[], drawn: string[]): string[] {
  // The expected order, without the rounds the list does not show
  return expected.filter((slug) => drawn.includes(slug))
}

test.describe('the rounds list', () => {
  test('lists the rounds taking entries and coming up in the order they open, then the finished ones newest first', async ({
    page,
  }) => {
    // The list on the fake, at a desktop width
    await openList(page, 900)

    // A function which finds one part of the list by its heading
    const partOf = (heading: string) =>
      page.locator('section').filter({ has: page.getByRole('heading', { name: heading }) })

    // The rounds under each heading
    const scheduled = await slugsOf(blocksIn(partOf(areaCopy.scheduledRoundsHeading)))
    const finished = await slugsOf(blocksIn(partOf(areaCopy.finishedRoundsHeading)))

    // At least two scheduled rounds are drawn on any date, so their order says something. The finished part
    // holds none for the weeks after a school year starts
    expect(scheduled.length).toBeGreaterThan(1)

    // Each part draws only its own rounds, in order
    expect(scheduled).toEqual(onlyDrawn(SCHEDULED_ROUNDS, scheduled))
    expect(finished).toEqual(onlyDrawn(FINISHED_ROUNDS, finished))
  })

  test('starts the rounds taking entries open and every other round folded', async ({ page }) => {
    // The list on the fake, at a desktop width
    await openList(page, 900)

    // Every round drawn
    const drawn = await slugsOf(blocksIn(page))

    // And the ones among them that are open
    const open = await openRoundsIn(page)

    // The rounds taking entries, and no others
    expect(open).toEqual(onlyDrawn(ROUNDS_TAKING_ENTRIES, drawn))
  })

  test('opens a round on its row, names it on the address, and opens on it from a link', async ({
    page,
  }) => {
    // The list on the fake, at a desktop width
    await openList(page, 900)

    // A round that starts folded, opened
    const slug = await firstFoldedRound(page)
    await pressRow(page, slug)

    // Which the address now names
    await expect(page).toHaveURL(new RegExp(`\\?round=${slug}$`))

    // That address, opened afresh
    await page.goto(page.url())

    // The round is open again, once the list has drawn it
    await expect(rowOf(page, slug)).toHaveAttribute('aria-expanded', 'true', {
      timeout: SETTLE_TIMEOUT_MS,
    })
  })

  test('brings the round a link names into view, however far down the list it is', async ({
    page,
  }) => {
    // The list on the fake, at a phone width
    await openList(page, 320)

    // The rounds in the order they are drawn
    const drawn = await slugsOf(blocksIn(page))

    // The round drawn last, which a window this short shows nothing of at first
    const lastRound = drawn[drawn.length - 1]

    // The list, opened afresh on a link to that round
    await page.goto(`${LIST_PATH}?round=${lastRound}`)

    // The round is on screen, once the list has drawn it
    await expect(roundBlockOf(page, lastRound)).toBeInViewport({ timeout: SETTLE_TIMEOUT_MS })
  })

  test('keeps the focus on a row as its round opens and folds', async ({ page }) => {
    // The list on the fake, at a desktop width
    await openList(page, 900)

    // A round that starts folded, its row focused
    const row = rowOf(page, await firstFoldedRound(page))
    await row.focus()

    // The round opened from the keyboard
    await page.keyboard.press('Enter')
    await expect(row).toHaveAttribute('aria-expanded', 'true')

    // The focus is still on the row
    await expect(row).toBeFocused()

    // The round folded from the keyboard
    await page.keyboard.press('Enter')
    await expect(row).toHaveAttribute('aria-expanded', 'false')

    // The focus is still on the row
    await expect(row).toBeFocused()
  })

  // The checks that hold the list still, at each width
  for (const width of WIDTHS) {
    test(`holds still every round above the pressed one as a round opens and folds, at ${width} px`, async ({
      page,
    }) => {
      // The list on the fake
      await openList(page, width)

      // A round that starts folded
      const slug = await firstFoldedRound(page)

      // Brought to mid-window, with other rounds above it and below it
      await centreRow(page, slug)

      // Where every row sits
      const before = await rowTops(page)

      // Where the pressed round stands among them
      const index = (await slugsOf(blocksIn(page))).indexOf(slug)

      // The round opened
      await pressRow(page, slug)

      // Where every row sits now
      const opened = await rowTops(page)

      // The pressed row and every row above it are where they were
      for (const [place, top] of before.slice(0, index + 1).entries()) {
        expect(opened[place]).toBeCloseTo(top, POSITION_DECIMALS)
      }

      // The round folded again
      await pressRow(page, slug)

      // Where every row sits now
      const folded = await rowTops(page)

      // Every row, those below included, is back where it was
      for (const [place, top] of before.entries()) {
        expect(folded[place]).toBeCloseTo(top, POSITION_DECIMALS)
      }
    })

    test(`holds still the time left on a round taking entries as it folds and opens, at ${width} px`, async ({
      page,
    }) => {
      // The list on the fake
      await openList(page, width)

      // The first round saying how long is left, which is the first round taking entries
      const running = blocksIn(page).filter({ hasText: / left/ }).first()
      const [slug] = await slugsOf(running)

      // Brought to mid-window
      await centreRow(page, slug)

      // The time left as drawn now, the one place it shows whether the round is open or folded
      const timeLeft = running.getByText(/ left$/).filter({ visible: true })

      // A function which reads where it sits, by its right edge and its top
      const placeOf = async () => {
        // The box the text occupies
        const box = await timeLeft.boundingBox()

        // A time left that is not on screen has no place
        if (box === null) throw new Error('The time left is not on screen')

        // Its right edge and its top
        return { right: box.x + box.width, top: box.y }
      }

      // Where it sits, and where every row sits
      const before = await placeOf()
      const rowsBefore = await rowTops(page)

      // Where the pressed round stands among the rows
      const index = (await slugsOf(blocksIn(page))).indexOf(slug)

      // The round folded
      await pressRow(page, slug)

      // Where the time left and every row sit now
      const folded = await placeOf()
      const rowsFolded = await rowTops(page)

      // The round opened again
      await pressRow(page, slug)

      // Where the time left sits now
      const reopened = await placeOf()

      // The time left stays where it was, folded and open
      for (const place of [folded, reopened]) {
        expect(place.right).toBeCloseTo(before.right, POSITION_DECIMALS)
        expect(place.top).toBeCloseTo(before.top, POSITION_DECIMALS)
      }

      // And the pressed row and every row above it did not move when it folded
      for (const [place, top] of rowsBefore.slice(0, index + 1).entries()) {
        expect(rowsFolded[place]).toBeCloseTo(top, POSITION_DECIMALS)
      }
    })
  }
})

test.describe('the school year menu', () => {
  test('names the year the list shows and offers an earlier one', async ({ page }) => {
    // The list, with a school year before every other
    await openList(page, 900, { hasEarlierSchoolYear: true })

    // The year the button reads
    const shownYear = (await yearMenuOf(page).innerText()).trim()

    // The menu, opened
    const years = await openYearMenu(page)

    // It checks the year the button reads
    await expect(page.getByRole('menuitemcheckbox', { name: shownYear, exact: true })).toBeChecked()

    // And ends on a year before it, which is not the one showing
    await expect(years.last()).not.toBeChecked()
    await expect(years.last()).not.toHaveText(shownYear)
  })

  test('shows only the rounds of the year picked, opens the one it opens on and puts it on the address', async ({
    page,
  }) => {
    // The list, with a school year before every other
    await openList(page, 900, { hasEarlierSchoolYear: true })

    // The menu, opened
    const years = await openYearMenu(page)

    // The oldest year in it, named
    const earlierYear = (await years.last().innerText()).trim()

    // And picked
    await years.last().click()

    // The button reads the year picked
    await expect(yearMenuOf(page)).toHaveText(earlierYear)

    // The list holds that year's rounds and no others, the newer first
    await expect.poll(() => slugsOf(blocksIn(page))).toEqual(EARLIER_ROUND_SLUGS.toReversed())

    // The newer of them is open, the older folded
    const [older, newer] = EARLIER_ROUND_SLUGS
    await expect(rowOf(page, newer)).toHaveAttribute('aria-expanded', 'true')
    await expect(rowOf(page, older)).toHaveAttribute('aria-expanded', 'false')

    // And the address names the open one
    await expect(page).toHaveURL(new RegExp(`[?&]round=${newer}(&|$)`))
  })

  test('changes nothing when the year already showing is picked', async ({ page }) => {
    // The list, with a school year before every other
    await openList(page, 900, { hasEarlierSchoolYear: true })

    // A round that starts folded
    const slug = await firstFoldedRound(page)

    // Opened by the reader
    await pressRow(page, slug)

    // Which the address names now
    await expect(page).toHaveURL(new RegExp(`[?&]round=${slug}(&|$)`))

    // The year the button reads
    const shownYear = (await yearMenuOf(page).innerText()).trim()

    // The rounds drawn, and the ones among them that are open
    const drawn = await slugsOf(blocksIn(page))
    const open = await openRoundsIn(page)

    // The menu, opened
    await openYearMenu(page)

    // The year already showing, picked again
    await page.getByRole('menuitemcheckbox', { name: shownYear, exact: true }).click()

    // The menu has closed, and the page has had time to do anything about it
    await expect(page.getByRole('menuitemcheckbox').first()).toBeHidden()
    await twoFramesLater(page)

    // The same rounds are drawn and open, and the address still names the round the reader opened
    expect(await slugsOf(blocksIn(page))).toEqual(drawn)
    expect(await openRoundsIn(page)).toEqual(open)
    await expect(page).toHaveURL(new RegExp(`[?&]round=${slug}(&|$)`))
  })
})
