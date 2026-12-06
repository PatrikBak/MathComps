import type { Locator, Page } from '@playwright/test'

import { TURN_ID_ATTRIBUTE } from '@/components/features/defense/hooks/use-reveal-pointed-turn'

import messages from '../messages/en.json'
import { BACKEND_ORIGIN } from './support/backend-routes'
import {
  actionsCopy,
  areaPath,
  chatCopy,
  openExistingDefense,
  transcriptOf,
} from './support/competitions'
import {
  COMPETITION_SLUG,
  type HostedBackend,
  installHostedBackend,
  problemIdOf,
} from './support/hosted-backend'
import { conversationOf, installQueueBackend, QUEUE_PATH } from './support/review-backend'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** What praising a reply is called, on its control and on the mark it leaves. */
const PRAISE = chatCopy.reportCategories.praise

/**
 * Opens the conversation the competition's first problem already holds, and waits until it can be acted on.
 *
 * @param page - The page the competition's area is open on.
 */
async function openSeededConversation(page: Page): Promise<void> {
  // The problem's newest conversation, pressed
  await openExistingDefense(page)

  // A conversation opened on a saved defense offers nothing until its resume settles, and the composer going live
  // is that resume landing
  await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Picks out the seeded conversation's first reply, by the praise control every reply carries whatever was said
 * about it.
 *
 * @param page - The page the conversation is open on.
 *
 * @returns The reply.
 */
function firstReplyOf(page: Page): Locator {
  // The first turn holding a praise control
  return transcriptOf(page)
    .locator(TURN_ID_ATTRIBUTE.anySelector)
    .filter({ has: page.getByRole('button', { name: PRAISE, exact: true }) })
    .first()
}

/**
 * Complains about a reply through its flag, naming one way it went wrong, and waits until the complaint stands.
 *
 * @param page - The page the conversation is open on.
 * @param reply - The reply complained about.
 */
async function complainAbout(page: Page, reply: Locator): Promise<void> {
  // The flag opened
  await reply.getByRole('button', { name: chatCopy.report, exact: true }).click()

  // Naming one way she went wrong
  await page
    .getByRole('checkbox', { name: chatCopy.reportCategories.misunderstood, exact: true })
    .check()

  // Sent
  await page.getByRole('button', { name: actionsCopy.submit, exact: true }).click()

  // The flag stands filled, offering to change what was said
  await expect(reply.getByRole('button', { name: chatCopy.reported, exact: true })).toBeVisible({
    timeout: SETTLE_TIMEOUT_MS,
  })
}

/**
 * Reads what the backend holds against each of the seeded conversation's replies.
 *
 * @param backend - The fake backend the page reads.
 *
 * @returns The categories of each report it holds, in the order they were filed.
 */
function heldReports(backend: HostedBackend): string[][] {
  // The seeded conversation, the only one the first problem holds
  const [session] = backend.sessionsAbout(problemIdOf(COMPETITION_SLUG, 1))

  // Each of its reports, by what it names
  return session?.reports.map((report) => [...report.categories]) ?? []
}

test.describe('a student praising a reply', () => {
  test('takes one tap to praise a reply and another to take it back', async ({ page }) => {
    // A student with a conversation already held inside a competition
    const backend = await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // And the conversation
    await openSeededConversation(page)

    // The praise control on her first reply
    const praise = transcriptOf(page).getByRole('button', { name: PRAISE, exact: true }).first()

    // Not pressed on a reply nobody has praised
    await expect(praise).toHaveAttribute('aria-pressed', 'false')

    // Tapped
    await praise.click()

    // Pressed at once
    await expect(praise).toHaveAttribute('aria-pressed', 'true')

    // And on the record as praise alone
    await expect.poll(() => heldReports(backend)).toEqual([['praise']])

    // Read again from scratch
    await page.reload()

    // With the conversation opened again
    await openSeededConversation(page)

    // Which shows the reply praised, as the backend reads it back
    await expect(praise).toHaveAttribute('aria-pressed', 'true')

    // Tapped again
    await praise.click()

    // Pressed no longer
    await expect(praise).toHaveAttribute('aria-pressed', 'false')

    // And off the record, the reply carrying nothing
    await expect.poll(() => heldReports(backend)).toEqual([])
  })

  test('lets praise replace a complaint, and asks about a praised reply afresh', async ({
    page,
  }) => {
    // A student with a conversation already held inside a competition
    const backend = await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // And the conversation
    await openSeededConversation(page)

    // Her first reply
    const reply = firstReplyOf(page)

    // Complained about through the flag
    await complainAbout(page, reply)

    // Then praised
    await reply.getByRole('button', { name: PRAISE, exact: true }).click()

    // Which takes the complaint's place: the praise pressed
    await expect(reply.getByRole('button', { name: PRAISE, exact: true })).toHaveAttribute(
      'aria-pressed',
      'true'
    )

    // And the flag back to filing a fresh complaint
    await expect(reply.getByRole('button', { name: chatCopy.report, exact: true })).toBeVisible()

    // The record holding the praise alone
    await expect.poll(() => heldReports(backend)).toEqual([['praise']])

    // The flag opened on the praised reply
    await reply.getByRole('button', { name: chatCopy.report, exact: true }).click()

    // Asks afresh, sending a new complaint rather than saving a revision, since praise is no complaint
    await expect(page.getByRole('button', { name: actionsCopy.submit, exact: true })).toBeVisible()

    // And offers nothing to take back
    await expect(page.getByRole('button', { name: actionsCopy.remove, exact: true })).toHaveCount(0)
  })

  test('warns when praise replaces a complaint, and puts the complaint back on undo', async ({
    page,
  }) => {
    // A student with a conversation already held inside a competition
    const backend = await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // And the conversation
    await openSeededConversation(page)

    // Her first reply
    const reply = firstReplyOf(page)

    // Complained about through the flag
    await complainAbout(page, reply)

    // Praised in its place
    await reply.getByRole('button', { name: PRAISE, exact: true }).click()

    // The warning that the complaint is gone, once the praise is on the record
    await expect(page.getByText(chatCopy.praiseReplacedComplaint, { exact: true })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Undone from it
    await page.getByRole('button', { name: actionsCopy.undo, exact: true }).click()

    // The complaint back on screen, the flag filled again
    await expect(reply.getByRole('button', { name: chatCopy.reported, exact: true })).toBeVisible()

    // And the praise not pressed
    await expect(reply.getByRole('button', { name: PRAISE, exact: true })).toHaveAttribute(
      'aria-pressed',
      'false'
    )

    // The record holding the complaint again
    await expect.poll(() => heldReports(backend)).toEqual([['misunderstood']])
  })

  test('shows the complaint again when praise in its place is refused', async ({ page }) => {
    // A student with a conversation already held inside a competition
    const backend = await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // And the conversation
    await openSeededConversation(page)

    // Her first reply
    const reply = firstReplyOf(page)

    // Complained about through the flag
    await complainAbout(page, reply)

    // The next report the backend is sent, refused
    await page.route(
      `${BACKEND_ORIGIN}/defense/sessions/*/turns/*/report`,
      (route) => route.fulfill({ status: 500, body: '' }),
      { times: 1 }
    )

    // Praised in its place
    await reply.getByRole('button', { name: PRAISE, exact: true }).click()

    // The refusal said
    await expect(page.getByText(chatCopy.feedbackError, { exact: true })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And the complaint back on screen, the flag filled again
    await expect(reply.getByRole('button', { name: chatCopy.reported, exact: true })).toBeVisible()

    // And the praise not pressed
    await expect(reply.getByRole('button', { name: PRAISE, exact: true })).toHaveAttribute(
      'aria-pressed',
      'false'
    )

    // The record still holding the complaint
    expect(heldReports(backend)).toEqual([['misunderstood']])
  })
})

test.describe('a reader of a praised conversation', () => {
  test('sees the praise as praise', async ({ page }) => {
    // One conversation, whose author praised Mathilda's reply
    const conversation = conversationOf('first@students.test', '2026-09-27T10:00:00Z')

    // Held in the queue
    await installQueueBackend(page, [conversation], { praised: [conversation.id] })

    // Open the queue
    await page.goto(QUEUE_PATH)

    // And the conversation, from its card
    await page.getByText('first@students.test').click({ timeout: SETTLE_TIMEOUT_MS })

    // The dialog it opens in
    const dialog = page.getByRole('dialog')

    // The reply marked as praised
    await expect(dialog.getByRole('img', { name: PRAISE, exact: true })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And not as complained about
    await expect(dialog.getByRole('img', { name: chatCopy.report, exact: true })).toHaveCount(0)

    // Read back under the conversation in the author's own words
    await expect(dialog.getByText(PRAISE, { exact: true })).toBeVisible()

    // With nothing said about a comment, since praise asks for none
    await expect(
      dialog.getByText(messages.conversationReview.authorNoComment, { exact: true })
    ).toHaveCount(0)
  })
})
