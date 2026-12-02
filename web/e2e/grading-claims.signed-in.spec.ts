import messages from '../messages/en.json'
import { expectDialogFor } from './support/conversation-review'
import { installGradingBackend } from './support/grading-backend'
import { BOARD_PATH, cellOf, GROUP_SLUG, openGrade } from './support/grading-board'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The copy of a grade's claim, in English. */
const claimCopy = messages.admin.grading.claim

/** The copy of a grade's own controls, in English. */
const panelCopy = messages.admin.grades.panel

/** What the open answer and the cell say while Martin holds a grade. */
const HELD_BY_MARTIN = claimCopy.heldBy.replace('{name}', 'Martin')

test.describe('a claim on a grade', () => {
  test('shows on its cell once taken in the open answer, as the server holds it, until it is released', async ({
    page,
  }) => {
    // A backend serving the test group's board, nobody holding anything
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, open
    const dialog = await openGrade(page, 'Ada', 1)

    // Taken by the reader
    await dialog.getByRole('button', { name: claimCopy.claim }).click()

    // Said in the open answer
    await expect(dialog.getByText(claimCopy.heldByYou, { exact: true })).toBeVisible()

    // Held on the server
    await expect.poll(() => backend.claimOf('ada', 'p1')?.isOwn).toBe(true)

    // The board read afresh from the server, with no answer open
    await page.goto(BOARD_PATH)

    // Still held, as the server keeps it
    await expect(cellOf(page, 'Ada', 1)).toContainText(claimCopy.heldByYou, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Opened again
    await cellOf(page, 'Ada', 1).click()

    // Released
    await page.getByRole('dialog').getByRole('button', { name: claimCopy.release }).click()

    // Free to take again
    await expect(
      page.getByRole('dialog').getByRole('button', { name: claimCopy.claim })
    ).toBeVisible()

    // Released on the server too
    await expect.poll(() => backend.claimOf('ada', 'p1')).toBeNull()

    // The board read afresh
    await page.goto(BOARD_PATH)

    // Free there as well
    await expect(cellOf(page, 'Ada', 1)).toHaveText('?', { timeout: SETTLE_TIMEOUT_MS })
  })

  test('steps over a cell another grader holds either way, never one the reader holds, and still opens it', async ({
    page,
  }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Martin holding Cyril's first problem
    backend.claimAs('Martin', 'cyril', 'p1')

    // Ada's second problem, the pair after Cyril's on the walk
    const dialog = await openGrade(page, 'Ada', 2)

    // Taken by the reader, once the open answer says so
    await dialog.getByRole('button', { name: claimCopy.claim }).click()
    await expect(dialog.getByText(claimCopy.heldByYou, { exact: true })).toBeVisible()

    // One step back
    await page.keyboard.press('k')

    // Past Cyril's, onto Bruno's first problem
    await expectDialogFor(dialog, 'Bruno')

    // One step on
    await page.keyboard.press('j')

    // Past Cyril's again, onto Ada's second problem, which the reader holds and so is still stopped on
    await expectDialogFor(dialog, 'Ada')
    await expect(dialog.getByText('Problem 2', { exact: true })).toBeVisible()

    // The dialog closed
    await page.keyboard.press('Escape')

    // Martin's hold on Cyril's cell
    await expect(cellOf(page, 'Cyril', 1)).toContainText(HELD_BY_MARTIN)

    // Cyril's cell, still opening
    await cellOf(page, 'Cyril', 1).click()

    // The open answer, saying who holds it and offering nobody else to take it
    await expectDialogFor(dialog, 'Cyril')
    await expect(dialog.getByText(HELD_BY_MARTIN, { exact: true })).toBeVisible()
    await expect(dialog.getByRole('button', { name: claimCopy.claim })).toHaveCount(0)
  })

  test('puts back what the server holds when it refuses a claim', async ({ page }) => {
    // A backend serving the test group's board, nobody holding anything yet
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, open while nobody holds it
    const dialog = await openGrade(page, 'Ada', 1)

    // Martin takes it on the server before the page knows
    backend.claimAs('Martin', 'ada', 'p1')

    // Taken from the page too, which the server refuses
    await dialog.getByRole('button', { name: claimCopy.claim }).click()

    // Told why
    await expect(page.getByText(messages.apiErrors.HostedGradeClaimed)).toBeVisible()

    // Martin's hold, as the server has it, in place of the reader's
    await expect(dialog.getByText(HELD_BY_MARTIN, { exact: true })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
    await expect(dialog.getByText(claimCopy.heldByYou, { exact: true })).toHaveCount(0)
  })

  test('takes itself off a grade made final', async ({ page }) => {
    // A backend serving the test group's board, nobody holding anything
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's second problem, pre-graded a 4
    const dialog = await openGrade(page, 'Ada', 2)

    // Taken by the reader, once the open answer says so
    await dialog.getByRole('button', { name: claimCopy.claim }).click()
    await expect(dialog.getByText(claimCopy.heldByYou, { exact: true })).toBeVisible()

    // Made final
    await dialog.getByRole('button', { name: panelCopy.makeFinal }).click()

    // Confirmed
    await page
      .getByRole('dialog', { name: panelCopy.finalConfirmTitle })
      .getByRole('button', { name: panelCopy.makeFinal })
      .click()

    // Final, once the panel says so
    await expect(dialog.getByText(panelCopy.final, { exact: true })).toBeVisible()

    // Nobody left to grade it, so nobody holds it and nobody can take it
    await expect(dialog.getByText(claimCopy.heldByYou, { exact: true })).toHaveCount(0)
    await expect(dialog.getByRole('button', { name: claimCopy.claim })).toHaveCount(0)
  })

  test("shows another grader's claim without a reload once every student is done", async ({
    page,
  }) => {
    // The clock under the test's hand, so the next read comes when the test says
    await page.clock.install()

    // A backend serving the test group's board, every student long done, Ada's first problem still ungraded
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // The board, opened
    await page.goto(BOARD_PATH)

    // Cyril's first problem free, once the board is up
    await expect(cellOf(page, 'Cyril', 1)).toHaveText('?', { timeout: SETTLE_TIMEOUT_MS })

    // Martin takes Cyril's first problem
    backend.claimAs('Martin', 'cyril', 'p1')

    // Long enough for the board to be read again
    await page.clock.fastForward('00:31')

    // His hold on the cell, once the read has landed
    await expect(cellOf(page, 'Cyril', 1)).toContainText(HELD_BY_MARTIN, {
      timeout: SETTLE_TIMEOUT_MS,
    })
  })
})
