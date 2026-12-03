import type { Locator, Page } from '@playwright/test'

import { PROBLEM_CARD_ATTRIBUTE } from '@/components/features/problems/constants/problem-list-attributes'

import messages from '../messages/en.json'
import { filtersCopy, NARROW_BAR_WINDOW } from './support/archive-filters'
import { PROBLEMS_PATH, stubUserLists } from './support/backend-routes'
import { searchAnswerWith, stubProblemActions, stubSearchAnswer } from './support/problem-actions'
import { waitForClerk } from './support/session'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The copy the problem cards read under, taken from the app's own English messages. */
const problemsCopy = messages.problems

/** The problem whose card the menu belongs to. */
const PROBLEM = 'tst-2020-1'

/** The list the reader keeps. */
const LIST_ID = 'study-group'

/** What that list is called wherever the reader is offered it. */
const LIST_NAME = 'Study group'

/**
 * Opens the archive on a phone, holding one problem and one list of the reader's, then opens the problem's card menu
 * and presses its row putting the problem on a list from the keyboard.
 *
 * @param page - The page to open it on.
 *
 * @returns The menu's panel, showing the reader's lists.
 */
async function openCardMenuOnLists(page: Page): Promise<Locator> {
  // One list of the reader's, not holding the problem yet
  await stubUserLists(page, () => ({
    likedCount: 0,
    lists: [{ contentId: LIST_ID, name: LIST_NAME, problemCount: 0, isShared: false }],
  }))

  // The problem, alone in the archive
  await stubSearchAnswer(page, searchAnswerWith({ [PROBLEM]: {} }))

  // Every action accepted
  await stubProblemActions(page)

  // A phone, where the card keeps its actions in its menu
  await page.setViewportSize(NARROW_BAR_WINDOW)
  await page.goto(PROBLEMS_PATH)

  // Clerk up, so the menu knows the reader is signed in
  await waitForClerk(page)

  // The card's menu, opened
  await page
    .locator(`[${PROBLEM_CARD_ATTRIBUTE.name}="${PROBLEM}"]`)
    .getByRole('button', { name: problemsCopy.moreActions })
    .click({ timeout: SETTLE_TIMEOUT_MS })

  // The menu's panel
  const panel = page.getByRole('dialog')

  // Its row putting the problem on a list, pressed from the keyboard
  await panel.getByRole('button', { name: problemsCopy.addToList }).press('Enter')

  // The lists on the panel
  await expect(panel.getByRole('button', { name: LIST_NAME })).toBeVisible()

  // The panel
  return panel
}

test.describe('the menu of a problem’s card', () => {
  test('swaps its rows for the reader’s lists in place, the first list taking the focus', async ({
    page,
  }) => {
    // The menu on the lists
    const panel = await openCardMenuOnLists(page)

    // The focus on the first list, since the row that held it is gone
    await expect(panel.getByRole('button', { name: LIST_NAME })).toBeFocused()
  })

  test('stays open when Escape gives up naming a new list, and closes on the next Escape', async ({
    page,
  }) => {
    // The menu on the lists
    const panel = await openCardMenuOnLists(page)

    // The row opening a new list, pressed
    const newList = panel.getByRole('button', { name: filtersCopy.newList })
    await newList.click()

    // The name field open
    const field = panel.getByPlaceholder(filtersCopy.newListPlaceholder)
    await expect(field).toBeVisible()

    // Escape in the field
    await field.press('Escape')

    // The name given up
    await expect(field).toBeHidden()

    // The lists still offered
    await expect(panel.getByRole('button', { name: LIST_NAME })).toBeVisible()

    // The focus back on the row that opened the field
    await expect(newList).toBeFocused()

    // Escape again
    await page.keyboard.press('Escape')

    // The menu shut
    await expect(panel).toBeHidden()
  })

  test('opens the list manager from the lists', async ({ page }) => {
    // The menu on the lists
    const panel = await openCardMenuOnLists(page)

    // The reader asks to manage the lists
    await panel.getByRole('button', { name: filtersCopy.manageLists }).click()

    // The manager open
    await expect(page.getByRole('heading', { name: filtersCopy.manageLists })).toBeVisible()
  })
})
