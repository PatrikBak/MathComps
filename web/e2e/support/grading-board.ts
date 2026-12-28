import type { Locator, Page } from '@playwright/test'

import { ROUTES } from '@/i18n/i18n'

import messages from '../../messages/en.json'
import { expect, SETTLE_TIMEOUT_MS } from './test'

/** The group whose board the grading tests open, unless one follows the way in from a round's panel. */
export const GROUP_SLUG = 'mc-test'

/** The test group's board, in English, which is the locale the assertions' copy is taken from. */
export const BOARD_PATH = `/en${ROUTES.ADMIN_GRADING.replace('[slug]', GROUP_SLUG)}`

/**
 * Finds the button of one student's grade on one problem.
 *
 * @param page - The page.
 * @param student - The student's name.
 * @param problemNumber - Which problem, by its place in the competition.
 *
 * @returns The cell's button.
 */
export function cellOf(page: Page, student: string, problemNumber: number): Locator {
  // The student's row, whose cells run place, country and school year, problems in order, then the sum
  const row = page.getByRole('row').filter({ has: page.getByRole('rowheader', { name: student }) })

  // The button in that problem's cell, past the place and the country and school year
  return row
    .getByRole('cell')
    .nth(problemNumber + 1)
    .getByRole('button')
}

/**
 * Opens the dialog of one student's cell from the test group's board, without waiting for what it shows: where
 * every part is a tab, the grade is not the part it opens on.
 *
 * @param page - The page.
 * @param student - The student's name.
 * @param problemNumber - Which problem, by its place in the competition.
 *
 * @returns The dialog the cell opens.
 */
export async function openCell(
  page: Page,
  student: string,
  problemNumber: number
): Promise<Locator> {
  // The board
  await page.goto(BOARD_PATH)

  // The cell, pressed once the board is up
  await cellOf(page, student, problemNumber).click({ timeout: SETTLE_TIMEOUT_MS })

  // The dialog it opens
  return page.getByRole('dialog')
}

/**
 * Opens one student's grade on one problem from the test group's board.
 *
 * @param page - The page.
 * @param student - The student's name.
 * @param problemNumber - Which problem, by its place in the competition.
 *
 * @returns The dialog the grade opens in.
 */
export async function openGrade(
  page: Page,
  student: string,
  problemNumber: number
): Promise<Locator> {
  // The dialog the grade opens in
  const dialog = await openCell(page, student, problemNumber)

  // Waited on until the grade's controls are up
  await expect(dialog.getByRole('group', { name: messages.admin.grades.panel.mark })).toBeVisible({
    timeout: SETTLE_TIMEOUT_MS,
  })

  // The dialog, ready to grade in
  return dialog
}
