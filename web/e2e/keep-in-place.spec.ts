import type { Locator, Page } from '@playwright/test'

import {
  GROWTH_PX,
  HARNESS_COPY,
  HARNESS_ROUTE,
} from '@/app/[locale]/dev/keep-in-place/keep-in-place-harness'

import {
  scrollWindowTo,
  scrollWindowToEnd,
  topInView,
  twoFramesLater,
  windowScroll,
} from './support/interaction'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The dev page showing a block that grows above a button and a tail that folds at the end of the page, in English. */
const HARNESS_PATH = `/en${HARNESS_ROUTE}`

/** A window short enough for the page to scroll. */
const WINDOW = { width: 900, height: 700 }

/** The decimals a position is compared to, none, so positions within half a pixel of each other agree. */
const POSITION_DECIMALS = 0

/** How far down the page the window starts, in pixels, with the button that grows the block above still in it. */
const SCROLLED_DOWN_PX = 200

/**
 * Where the window is scrolled to, and where a button stands in it.
 */
type WindowPlace = {
  /** How far the window is scrolled, in pixels. */
  scrollY: number
  /** The button's distance from the top of the window, in pixels. */
  buttonTop: number
}

/**
 * Reads where the window is scrolled to, and where a button stands in it.
 *
 * @param page - The page showing the harness.
 * @param button - The button.
 *
 * @returns The window's place, and the button's.
 */
async function windowPlaceOf(page: Page, button: Locator): Promise<WindowPlace> {
  // How far the window is scrolled
  const scrollY = await windowScroll(page)

  // The button's distance from the top of the window
  const buttonTop = await topInView(button)

  // The two together
  return { scrollY, buttonTop }
}

/**
 * Reads how much taller than its content the page is.
 *
 * @param page - The page showing the harness.
 *
 * @returns The extra height, in pixels.
 */
function heldHeightOf(page: Page): Promise<number> {
  // The page's height less what is drawn on it
  return page.evaluate(
    () => document.documentElement.scrollHeight - document.body.getBoundingClientRect().height
  )
}

/**
 * Presses a button without scrolling to it first, wherever it is on the page, and waits for the page to redraw.
 *
 * @param page - The page showing the harness.
 * @param button - The button.
 */
async function pressWhereTheWindowIs(page: Page, button: Locator): Promise<void> {
  // The press, delivered to the button wherever it is
  await button.dispatchEvent('click')

  // Two frames on, by which time the page has redrawn and the hook has done what it does
  await twoFramesLater(page)
}

/**
 * Opens the harness at a window size that scrolls, and waits until its buttons are drawn.
 *
 * @param page - The page to open it on.
 */
async function openHarness(page: Page): Promise<void> {
  // A window short enough for the page to scroll
  await page.setViewportSize(WINDOW)

  // The harness
  await page.goto(HARNESS_PATH)

  // Settled once its buttons are drawn
  await expect(page.getByRole('button', { name: HARNESS_COPY.grow })).toBeVisible({
    timeout: SETTLE_TIMEOUT_MS,
  })
}

test.describe('keeping a pressed element in place', () => {
  test('scrolls the window by the distance a block above the pressed button grew and shrank', async ({
    page,
  }) => {
    // The harness
    await openHarness(page)

    // The button that grows the block above it
    const grow = page.getByRole('button', { name: HARNESS_COPY.grow })

    // The window scrolled down to where the button is in view
    await scrollWindowTo(page, SCROLLED_DOWN_PX)

    // Where the window and the button stand
    const before = await windowPlaceOf(page, grow)

    // The block above grown
    await pressWhereTheWindowIs(page, grow)

    // Where they stand now
    const grown = await windowPlaceOf(page, grow)

    // The window went down by the growth, which leaves the button where it was
    expect(grown.scrollY).toBeCloseTo(before.scrollY + GROWTH_PX, POSITION_DECIMALS)
    expect(grown.buttonTop).toBeCloseTo(before.buttonTop, POSITION_DECIMALS)

    // The block above shrunk back
    await pressWhereTheWindowIs(page, grow)

    // Where they stand now
    const shrunk = await windowPlaceOf(page, grow)

    // The window went back up, and the button is where it was
    expect(shrunk.scrollY).toBeCloseTo(before.scrollY, POSITION_DECIMALS)
    expect(shrunk.buttonTop).toBeCloseTo(before.buttonTop, POSITION_DECIMALS)
  })

  test('holds the window still when folding leaves the page shorter than where the window is', async ({
    page,
  }) => {
    // The harness
    await openHarness(page)

    // The window at the end of the page
    await scrollWindowToEnd(page)

    // The button that folds the tail
    const fold = page.getByRole('button', { name: HARNESS_COPY.fold })

    // Where the window and the button stand
    const before = await windowPlaceOf(page, fold)

    // The tail folded, which leaves the page shorter than the window's place on it
    await pressWhereTheWindowIs(page, fold)

    // Where they stand now
    const after = await windowPlaceOf(page, fold)

    // The window did not move, and neither did the button in it
    expect(after.scrollY).toBeCloseTo(before.scrollY, POSITION_DECIMALS)
    expect(after.buttonTop).toBeCloseTo(before.buttonTop, POSITION_DECIMALS)
  })

  test('lets the page be as short as its content again once the window is back within it', async ({
    page,
  }) => {
    // The harness
    await openHarness(page)

    // The window at the end of the page
    await scrollWindowToEnd(page)

    // The tail folded, which leaves the page shorter than the window's place on it
    await pressWhereTheWindowIs(page, page.getByRole('button', { name: HARNESS_COPY.fold }))

    // The page is held taller than its content, where the window is past the end of that
    expect(await heldHeightOf(page)).toBeGreaterThan(1)

    // The window moved back to the top, within the shorter page
    await scrollWindowTo(page, 0)

    // The page is no taller than its content
    await expect.poll(() => heldHeightOf(page)).toBeLessThan(1)
  })

  test('holds the page no taller than its content when the window is within the shorter page', async ({
    page,
  }) => {
    // The harness, with the window at the top of the page
    await openHarness(page)

    // The tail folded from there
    await pressWhereTheWindowIs(page, page.getByRole('button', { name: HARNESS_COPY.fold }))

    // The page is no taller than its content
    expect(await heldHeightOf(page)).toBeLessThan(1)
  })
})
