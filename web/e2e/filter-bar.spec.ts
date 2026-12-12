import type { Locator, Page } from '@playwright/test'

import messages from '../messages/en.json'
import {
  barOverflowTrigger,
  filtersCopy,
  NARROW_BAR_WINDOW,
  openArchive,
  WIDE_BAR_WINDOW,
} from './support/archive-filters'
import { PROBLEMS_PATH, stubProblemSearch } from './support/backend-routes'
import { isWhollyInside } from './support/interaction'
import { expect, test } from './support/test'

/** How much narrower the window gets at each step from the wide one to the narrow one, in pixels. */
const NARROWING_STEP_PX = 40

/**
 * One action of the bar, as the bar and its overflow menu each name it.
 */
type BarActionNames = {
  /** The action's name on the bar. */
  onBar: string
  /** The action's name in the overflow menu. */
  inMenu: string
}

/** The bar's actions that can leave it, in the order they stand on it. */
const ACTIONS: BarActionNames[] = [
  { onBar: filtersCopy.markStatus, inMenu: filtersCopy.markStatus },
  { onBar: filtersCopy.competitions, inMenu: filtersCopy.competitionsOverview },
  { onBar: messages.problems.cardView.label, inMenu: messages.problems.cardView.label },
  { onBar: messages.ui.actions.share, inMenu: messages.ui.actions.share },
]

/**
 * Finds the row the bar's actions stand on, which ends in the reset.
 *
 * @param page - The page showing the archive.
 * @returns The row.
 */
function barRow(page: Page): Locator {
  // The reset's own row
  return page.getByRole('button', { name: filtersCopy.resetFilters }).locator('..')
}

/**
 * Waits until the bar has fitted its actions to its width, which is when nothing on its row sticks out past either
 * end of it.
 *
 * @param page - The page showing the archive.
 */
async function waitForBarToFit(page: Page): Promise<void> {
  // The row, and everything on it
  const row = barRow(page)
  const onRow = row.locator(':scope > *')

  // The first thing on the row inside it
  await expect.poll(() => isWhollyInside(onRow.first(), row)).toBe(true)

  // And the last thing on it
  await expect.poll(() => isWhollyInside(onRow.last(), row)).toBe(true)
}

/**
 * Reads which of the bar's actions stand on the bar.
 *
 * @param page - The page showing the archive.
 * @returns The actions on the bar, in the order of {@link ACTIONS}.
 */
async function actionsOnBar(page: Page): Promise<BarActionNames[]> {
  // The row the actions stand on
  const row = barRow(page)

  // Whether each action has a button on it
  const isOnBar = await Promise.all(
    ACTIONS.map((action) =>
      row.getByRole('button', { name: action.onBar, exact: true }).isVisible()
    )
  )

  // The actions that do
  return ACTIONS.filter((_action, index) => isOnBar[index])
}

/**
 * Reads what the overflow menu lists, opening it and closing it again.
 *
 * @param page - The page showing the archive.
 * @returns The name of each choice and row the menu lists, in the order it lists them.
 */
async function overflowMenuNames(page: Page): Promise<string[]> {
  // The overflow menu, opened from its trigger
  await barOverflowTrigger(page).click()

  // The menu
  const menu = page.getByRole('menu')

  // Showing
  await expect(menu).toBeVisible()

  // Each choice by the heading naming its group, each other row by its text, in the order the menu holds them
  const names = await menu.evaluate((menuElement) =>
    [...menuElement.querySelectorAll('[role="group"], [role="menuitem"]')].map((entry) => {
      // The id of the heading naming a choice's group, none on any other row
      const headingId = entry.getAttribute('aria-labelledby')

      // The heading's text, or the row's own
      return (headingId ? document.getElementById(headingId) : entry)?.textContent?.trim() ?? ''
    })
  )

  // Escape, which closes the menu
  await page.keyboard.press('Escape')

  // The menu gone
  await expect(menu).toHaveCount(0)

  // What the menu listed
  return names
}

test.describe('filter bar', () => {
  test('moves the actions it has no room for into the menu from the last, and brings them back', async ({
    page,
  }) => {
    // A window with room for every action
    await page.setViewportSize(WIDE_BAR_WINDOW)

    // The archive in it
    await openArchive(page)

    // Every action on the bar
    await expect.poll(() => actionsOnBar(page)).toEqual(ACTIONS)

    // What the menu lists at that width
    const menuAtWide = await overflowMenuNames(page)

    // None of the actions among what the menu lists
    expect(ACTIONS.filter((action) => menuAtWide.includes(action.inMenu))).toEqual([])

    // How many actions the bar holds at each width
    const counts: number[] = []

    // The window narrowed a step at a time, from the wide window to the narrow one
    for (
      let width = WIDE_BAR_WINDOW.width;
      width >= NARROW_BAR_WINDOW.width;
      width -= NARROWING_STEP_PX
    ) {
      // The window at this width
      await page.setViewportSize({ ...NARROW_BAR_WINDOW, width })

      // The bar fitted to it
      await waitForBarToFit(page)

      // The actions on the bar at this width
      const onBarHere = await actionsOnBar(page)

      // Always the first ones, the last having left first
      expect(onBarHere).toEqual(ACTIONS.slice(0, onBarHere.length))

      // Their count, kept for after the loop
      counts.push(onBarHere.length)
    }

    // Somewhere the bar held some of them but not all, which is where the order showed
    expect(counts.some((count) => count > 0 && count < ACTIONS.length)).toBe(true)

    // The actions still on the bar at the narrowest
    const onBar = await actionsOnBar(page)

    // The actions the menu lists, its other rows cut off
    const inMenu = (await overflowMenuNames(page)).slice(0, ACTIONS.length - onBar.length)

    // The ones on the bar lead, the menu's following in the same order
    expect([...onBar.map((action) => action.inMenu), ...inMenu]).toEqual(
      ACTIONS.map((action) => action.inMenu)
    )

    // The reset kept on the bar
    await expect(page.getByRole('button', { name: filtersCopy.resetFilters })).toBeVisible()

    // The window widened again
    await page.setViewportSize(WIDE_BAR_WINDOW)

    // Every action back on the bar
    await expect.poll(() => actionsOnBar(page)).toEqual(ACTIONS)
  })

  test('hands the focus to the chip taking the place of one removed from the keyboard', async ({
    page,
  }) => {
    // Every search answered with the fixture's page of problems
    await stubProblemSearch(page, () => null)

    // The archive, filtered by two tags
    await page.goto(`${PROBLEMS_PATH}?tags=geometry,algebra`)

    // The bar's row of tag chips
    const tagRow = page.getByText(`${filtersCopy.facets.tags}:`, { exact: true }).locator('..')

    // The first chip, where a key would reach it
    await tagRow.getByRole('button', { name: 'Geometry', exact: true }).focus()

    // Removed from the keyboard
    await page.keyboard.press('Enter')

    // The chip taking its place
    const algebra = tagRow.getByRole('button', { name: 'Algebra', exact: true })

    // Holding the focus
    await expect(algebra).toBeFocused()

    // The last chip, removed in turn
    await page.keyboard.press('Enter')

    // That chip gone, with no chip left to take its place
    await expect(algebra).toHaveCount(0)

    // The focus still held, not dropped to the page's body
    await expect
      .poll(() => page.evaluate(() => document.activeElement === document.body))
      .toBe(false)
  })
})
