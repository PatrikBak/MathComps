import type { Locator, Page } from '@playwright/test'

import {
  HARNESS_COPY,
  HARNESS_ROUTE,
  HARNESS_ROWS,
  type HarnessControl,
  type HarnessRow,
  MENU_ROW,
  PINNED_ROW,
  ROW_GAP_PX,
  ROW_MENU,
  ROW_PADDING_PX,
} from '@/app/[locale]/dev/fitted-row/fitted-row-harness'

import { twoFramesLater } from './support/interaction'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The dev page showing rows of fixed-width controls with nothing around them, in English. */
const HARNESS_PATH = `/en${HARNESS_ROUTE}`

/** A window at least `sm` wide, where every control takes its large width. */
const WIDE_WINDOW = { width: 1024, height: 700 }

/** A window narrower than `sm`, where every control takes its small width. */
const NARROW_WINDOW = { width: 480, height: 700 }

/** A row width narrower than any control, in pixels. */
const NARROWER_THAN_ANY_PX = 16

/** The pinned row's unpinned controls, which can leave it, in their order. */
const UNPINNED = PINNED_ROW.controls.slice(0, PINNED_ROW.controls.length - PINNED_ROW.pinnedCount)

/** The pinned row's controls that stay on it however narrow it gets. */
const PINNED = PINNED_ROW.controls.slice(UNPINNED.length)

/**
 * Which of a control's widths it takes.
 */
type ControlSize = keyof HarnessControl['width']

/**
 * How wide a row has to be to hold a run of controls side by side: their widths, the gaps between them and the
 * row's padding.
 *
 * @param controls - The run, at least one control long.
 * @param size - Which of their widths the controls take.
 *
 * @returns The row's width, in pixels.
 */
function rowWidthFor(controls: readonly HarnessControl[], size: ControlSize): number {
  // The controls' own widths
  const controlsWidth = controls.reduce((sum, control) => sum + control.width[size], 0)

  // Those, a gap between each two, and the padding on either side
  return controlsWidth + ROW_GAP_PX * (controls.length - 1) + ROW_PADDING_PX * 2
}

/**
 * Finds a row on the harness, its controls and nothing else.
 *
 * @param page - The page showing the harness.
 * @param row - The row.
 *
 * @returns The row.
 */
function rowOf(page: Page, row: HarnessRow): Locator {
  // The row inside its own section
  return page
    .getByRole('region', { name: row.title })
    .getByRole('group', { name: HARNESS_COPY.row })
}

/**
 * Sets how wide a row is, and waits until the row is that wide and has measured itself at that width.
 *
 * @param page - The page showing the harness.
 * @param row - The row.
 * @param width - The row's new width, in pixels.
 */
async function setRowWidth(page: Page, row: HarnessRow, width: number): Promise<void> {
  // The width typed into the row's own input
  await page
    .getByRole('region', { name: row.title })
    .getByLabel(HARNESS_COPY.width)
    .fill(String(width))

  // The row at that width
  await expect
    .poll(() => rowOf(page, row).evaluate((element) => element.getBoundingClientRect().width))
    .toBe(width)

  // Two frames on, by which time the row has measured itself at that width
  await twoFramesLater(page)
}

/**
 * Reads the names of what stands on a row, the menu among them while it stands.
 *
 * @param page - The page showing the harness.
 * @param row - The row.
 *
 * @returns The names, in the order they stand.
 */
function namesOnRow(page: Page, row: HarnessRow): Promise<string[]> {
  // Every button on the row, by what it shows
  return rowOf(page, row).getByRole('button').allTextContents()
}

/**
 * Waits until a row holds exactly some controls, and checks it still does two frames later, so that a row passing
 * through them on its way elsewhere fails.
 *
 * @param page - The page showing the harness.
 * @param row - The row.
 * @param controls - The controls it should hold, the menu among them where it should stand, in their order.
 */
async function expectRowToSettleOn(
  page: Page,
  row: HarnessRow,
  controls: readonly HarnessControl[]
): Promise<void> {
  // The names the row should show
  const names = controls.map((control) => control.name)

  // The row holding them
  await expect.poll(() => namesOnRow(page, row)).toEqual(names)

  // The row given time to move on
  await twoFramesLater(page)

  // And holding them still
  expect(await namesOnRow(page, row)).toEqual(names)
}

/**
 * Opens the harness, and waits until its rows are drawn.
 *
 * @param page - The page to open it on.
 */
async function openHarness(page: Page): Promise<void> {
  // The harness
  await page.goto(HARNESS_PATH)

  // Settled once its first row is drawn
  await expect(rowOf(page, PINNED_ROW)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
}

test.describe('fitted row', () => {
  test.use({ viewport: WIDE_WINDOW })

  test('leaves controls off from the last, a pixel short of each run, the pinned one staying at the end', async ({
    page,
  }) => {
    // The harness, its controls at their large widths
    await openHarness(page)

    // Each run of the first unpinned controls, from all of them down to one, each followed by the pinned ones.
    // The widths rise and fall, so a pixel short of some runs a later control would fit where the last one does not.
    for (let count = UNPINNED.length; count > 0; count -= 1) {
      // The first `count` unpinned controls, then the pinned ones
      const run = [...UNPINNED.slice(0, count), ...PINNED]

      // The row exactly as wide as the run
      await setRowWidth(page, PINNED_ROW, rowWidthFor(run, 'large'))

      // The whole run on the row
      await expectRowToSettleOn(page, PINNED_ROW, run)

      // The row a pixel narrower
      await setRowWidth(page, PINNED_ROW, rowWidthFor(run, 'large') - 1)

      // The last of the run's unpinned controls off the row, and no later one standing in its place
      await expectRowToSettleOn(page, PINNED_ROW, [...UNPINNED.slice(0, count - 1), ...PINNED])
    }
  })

  test('stands the menu last only while a control is off the row, keeping room for it', async ({
    page,
  }) => {
    // The harness, its controls at their large widths
    await openHarness(page)

    // The row exactly as wide as every control
    await setRowWidth(page, MENU_ROW, rowWidthFor(MENU_ROW.controls, 'large'))

    // Every control on it, and no menu
    await expectRowToSettleOn(page, MENU_ROW, MENU_ROW.controls)

    // The row a pixel narrower
    await setRowWidth(page, MENU_ROW, rowWidthFor(MENU_ROW.controls, 'large') - 1)

    // Every control but the last, alone and with the menu after it
    const allButLast = MENU_ROW.controls.slice(0, -1)
    const allButLastAndMenu = [...allButLast, ROW_MENU]

    // The last control off the row, the menu standing last in its place
    await expectRowToSettleOn(page, MENU_ROW, allButLastAndMenu)

    // The row exactly as wide as those controls and the menu
    await setRowWidth(page, MENU_ROW, rowWidthFor(allButLastAndMenu, 'large'))

    // All of them on the row
    await expectRowToSettleOn(page, MENU_ROW, allButLastAndMenu)

    // A pixel narrower, which would still hold those controls without the menu
    await setRowWidth(page, MENU_ROW, rowWidthFor(allButLastAndMenu, 'large') - 1)

    // One control more off the row, so that the menu keeps its room
    await expectRowToSettleOn(page, MENU_ROW, [...allButLast.slice(0, -1), ROW_MENU])
  })

  test('brings every control back once a narrowed row widens to hold them all', async ({
    page,
  }) => {
    // The harness, its controls at their large widths
    await openHarness(page)

    // Each row in turn
    for (const row of HARNESS_ROWS) {
      // How wide every control is side by side
      const fullWidth = rowWidthFor(row.controls, 'large')

      // The row exactly that wide
      await setRowWidth(page, row, fullWidth)

      // Every control on it
      await expectRowToSettleOn(page, row, row.controls)

      // The row narrowed below any control
      await setRowWidth(page, row, NARROWER_THAN_ANY_PX)

      // The row's pinned controls
      const pinned = row.controls.slice(row.controls.length - row.pinnedCount)

      // The row left holding only what never leaves: its pinned controls, then its menu where it has one
      await expectRowToSettleOn(page, row, row.menu === null ? pinned : [...pinned, row.menu])

      // The row widened back to exactly every control's width
      await setRowWidth(page, row, fullWidth)

      // Every control back on the row, and no menu
      await expectRowToSettleOn(page, row, row.controls)
    }
  })

  test('forgets the widths of the controls off the row once one on it changes size', async ({
    page,
  }) => {
    // The harness, its controls at their large widths
    await openHarness(page)

    // The row as wide as every control's small run, room at the large widths for the first two and the menu
    await setRowWidth(page, MENU_ROW, rowWidthFor(MENU_ROW.controls, 'small'))

    // The first two and the menu on it, the others off it, last measured at their large widths
    await expectRowToSettleOn(page, MENU_ROW, [...MENU_ROW.controls.slice(0, 2), ROW_MENU])

    // The window narrowed past the breakpoint, every control taking its small width, the row as wide as it was
    await page.setViewportSize(NARROW_WINDOW)

    // Every control back on the row, and no menu
    await expectRowToSettleOn(page, MENU_ROW, MENU_ROW.controls)
  })
})
