import type { Page } from '@playwright/test'

import { TURN_ID_ATTRIBUTE } from '@/components/features/defense/hooks/use-reveal-pointed-turn'
import { ROUND_ATTRIBUTE } from '@/components/features/hosted-competitions/constants/round-list-attributes'
import { MINUTE_MS } from '@/components/shared/utils/time-units'

import messages from '../messages/en.json'
import { addressOf } from './support/address'
import { LIST_PATH, showRound } from './support/competitions'
import { expectDialogFor, expectOnlyNotCounting } from './support/conversation-review'
import { installGradingBackend } from './support/grading-backend'
import { BOARD_PATH, cellOf, GROUP_SLUG, openCell, openGrade } from './support/grading-board'
import { FOLLOW_UP_ID, GROUP_NAME, LATE_REPLY_ID, PROPOSAL } from './support/grading-fixture'
import {
  CLOSED_ROUND_SLUG,
  installHostedBackend,
  OPEN_ROUND_SLUG,
  UPCOMING_ROUND_SLUG,
} from './support/hosted-backend'
import { userMenuCopy } from './support/interaction'
import { conversationOf, installQueueBackend } from './support/review-backend'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'
import { countDialogs } from './support/watchers'

/** The grading copy, in English. */
const copy = messages.admin.grading

/** The copy of one grade, in English. */
const gradeCopy = messages.admin.grades

/** The copy of the conversation dialog, in English. */
const conversationCopy = messages.conversationReview

/** The copy of what the AI suggests for a grade, in English. */
const proposalCopy = messages.admin.grades.proposal

/** The name of the step forward through the pairs. */
const NEXT = conversationCopy.next

/** The time zone the site writes its times in. */
const SITE_TIME_ZONE = 'Europe/Bratislava'

/**
 * Writes an instant the way the board's clock and pen markers write a time.
 *
 * @param instant - The instant, in epoch milliseconds.
 *
 * @returns The hour and minute, in English, in the site's time zone.
 */
function clockTime(instant: number): string {
  // The hour and minute, as the page writes them
  return new Intl.DateTimeFormat('en', { timeStyle: 'short', timeZone: SITE_TIME_ZONE }).format(
    instant
  )
}

/**
 * Writes an instant the way the grade panel writes when Final opens.
 *
 * @param instant - The instant, in epoch milliseconds.
 *
 * @returns The date, hour and minute, in English, in the site's time zone.
 */
function clockDateTime(instant: number): string {
  // The date, hour and minute, as the page writes them
  return new Intl.DateTimeFormat('en', {
    dateStyle: 'short',
    timeStyle: 'short',
    timeZone: SITE_TIME_ZONE,
  }).format(instant)
}

/**
 * Goes over to the review queue from the user menu, on the page already open.
 *
 * @param page - The page.
 */
async function openQueueFromMenu(page: Page): Promise<void> {
  // The menu
  await page.getByRole('button', { name: userMenuCopy.label }).click({ timeout: SETTLE_TIMEOUT_MS })

  // The queue, which the menu offers by its title
  await page.getByRole('menuitem', { name: messages.admin.defenseReview.title }).click()
}

test.describe('the way into grading', () => {
  test('leads from the open and closed rounds on the Mathilding page, and from no other', async ({
    page,
  }) => {
    // Rounds in every phase, the one closed three weeks back among them
    await installHostedBackend(page, 'ready')

    // A backend serving the board of the round closed three weeks back
    await installGradingBackend(page, CLOSED_ROUND_SLUG)

    // The Mathilding page
    await page.goto(LIST_PATH)

    // A function which finds the way into grading in one round's card
    const gradeLinkOf = (roundSlug: string) =>
      page
        .locator(ROUND_ATTRIBUTE.selectorFor(roundSlug))
        .getByRole('link', { name: messages.competitions.grade })

    // A round taking entries, opened
    await showRound(page, OPEN_ROUND_SLUG)

    // Which leads into its grading
    await expect(gradeLinkOf(OPEN_ROUND_SLUG)).toHaveAttribute('href', '/en/admin/grading/open')

    // A round still to come, opened
    await showRound(page, UPCOMING_ROUND_SLUG)

    // Which has nothing to grade yet
    await expect(gradeLinkOf(UPCOMING_ROUND_SLUG)).toHaveCount(0)

    // Nor does the practice one, which is never graded
    await expect(page.locator('a[href="/en/admin/grading/practice"]')).toHaveCount(0)

    // The round closed three weeks back, opened
    await showRound(page, CLOSED_ROUND_SLUG)

    // Which leads into its grading too
    await expect(gradeLinkOf(CLOSED_ROUND_SLUG)).toHaveAttribute(
      'href',
      '/en/admin/grading/past-21'
    )

    // Followed
    await gradeLinkOf(CLOSED_ROUND_SLUG).click()

    // Onto that round's board, named the way the Mathilding page names it, with the days it took entries
    await expect(page.getByRole('heading', { name: copy.title })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
    await expect(page.getByText(new RegExp(`^${GROUP_NAME}, .+ – .+$`))).toBeVisible()
    await expect(page.getByRole('rowheader', { name: 'Ada' })).toBeVisible()
  })
})

test.describe('the grading board', () => {
  test('orders the students by total, and switches between competitions', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // The board, opened
    await page.goto(BOARD_PATH)

    // Every student's name, top to bottom
    const names = page.getByRole('rowheader')

    // By name to begin with
    await expect(names).toHaveText(['Ada', 'Bruno', 'Cyril'], {
      useInnerText: true,
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Five entries by four students, Ada having entered both, counted once
    await expect(page.getByText('4 students', { exact: true })).toBeVisible()

    // Sorted by total
    await page.getByRole('button', { name: copy.grid.total }).click()

    // From the best, the student with nothing graded last
    await expect(names).toHaveText(['Bruno', 'Ada', 'Cyril'], { useInnerText: true })

    // The other competition
    await page.getByRole('button', { name: /^Intermediate/ }).click()

    // Its own students
    await expect(names).toHaveText(['Ada', 'Dora'], { useInnerText: true })
  })

  test('holds the rows where they stood while a mark moves them, until the grader asks', async ({
    page,
  }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // The board, opened
    await page.goto(BOARD_PATH)

    // Every student's name, top to bottom
    const names = page.getByRole('rowheader')

    // Sorted by total
    await page.getByRole('button', { name: copy.grid.total }).click({ timeout: SETTLE_TIMEOUT_MS })

    // From the best
    await expect(names).toHaveText(['Bruno', 'Ada', 'Cyril'], { useInnerText: true })

    // Cyril's first problem, opened
    await cellOf(page, 'Cyril', 1).click()

    // The dialog the grade opens in
    const dialog = page.getByRole('dialog')

    // A 5, which puts him ahead of Ada's 4
    await dialog
      .getByRole('group', { name: gradeCopy.panel.mark })
      .getByRole('button', { name: '5', exact: true })
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // The dialog closed
    await page.keyboard.press('Escape')

    // His row where it stood, with the mark in it
    await expect(cellOf(page, 'Cyril', 1)).toHaveText('5')
    await expect(names).toHaveText(['Bruno', 'Ada', 'Cyril'], { useInnerText: true })

    // The way to show the new order, asked for
    await page.getByRole('button', { name: copy.showWhatsNew }).click()

    // Which moves him up, takes the button away, and puts the focus on the progress line above the rows
    await expect(names).toHaveText(['Bruno', 'Cyril', 'Ada'], { useInnerText: true })
    await expect(page.getByRole('button', { name: copy.showWhatsNew })).toHaveCount(0)
    await expect(page.getByText(/ graded, /)).toBeFocused()
  })

  test('holds back a student who writes for the first time until the grader asks, counting them in the places meanwhile', async ({
    page,
  }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // The board, opened
    await page.goto(BOARD_PATH)

    // Every student's name, top to bottom
    const names = page.getByRole('rowheader')

    // By name to begin with
    await expect(names).toHaveText(['Ada', 'Bruno', 'Cyril'], {
      useInnerText: true,
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Zora writes about the first problem for the first time, her name sorting her last, and another grader gives her
    // a 7, the best total on the board
    backend.enter('Zora', 'p1', 7)

    // Cyril's first problem, opened
    await cellOf(page, 'Cyril', 1).click()

    // A 5 for him meanwhile, after which the board is read again
    await page
      .getByRole('dialog')
      .getByRole('group', { name: gradeCopy.panel.mark })
      .getByRole('button', { name: '5', exact: true })
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // The dialog closed
    await page.keyboard.press('Escape')

    // The way to show her, offered, with nobody moved meanwhile
    const showWhatsNew = page.getByRole('button', { name: copy.showWhatsNew })
    await expect(showWhatsNew).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
    await expect(names).toHaveText(['Ada', 'Bruno', 'Cyril'], { useInnerText: true })

    // Bruno's 6 placed behind her 7, though she isn't shown yet
    await expect(
      page
        .getByRole('row')
        .filter({ has: page.getByRole('rowheader', { name: 'Bruno' }) })
        .getByRole('cell')
        .first()
    ).toHaveText('2')

    // Asked for
    await showWhatsNew.click()

    // Which shows her in her place by name
    await expect(names).toHaveText(['Ada', 'Bruno', 'Cyril', 'Zora'], { useInnerText: true })
  })

  test('reads a pair whole, and walks every pair with a conversation', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, the first pair on the walk
    const dialog = await openGrade(page, 'Ada', 1)

    // Who and what, and where it sits on the walk
    await expectDialogFor(dialog, 'Ada')
    await expect(dialog.getByText('Problem 1', { exact: true })).toBeVisible()
    await expect(dialog.getByText('1 of 5', { exact: true })).toBeVisible()

    // What she said about her own solution
    await expect(dialog.getByText('I think it is complete.')).toBeVisible()

    // Her first conversation, open to begin with
    await expect(dialog.getByText('Answer 1 by ada on p1.')).toBeVisible()

    // Her second, picked
    await dialog.getByRole('button', { name: /^Conversation 2/ }).click()

    // Which shows her answer in it
    await expect(dialog.getByText('Answer 2 by ada on p1.')).toBeVisible()

    // Down the first problem, then the second, passing Bruno, who never spoke about it
    const walk = [
      ['Bruno', 'Problem 1'],
      ['Cyril', 'Problem 1'],
      ['Ada', 'Problem 2'],
      ['Cyril', 'Problem 2'],
    ]

    // Each pair along the walk, one step at a time
    for (const [student, problem] of walk) {
      // One step along
      await page.keyboard.press('j')

      // Lands on the next pair
      await expectDialogFor(dialog, student)
      await expect(dialog.getByText(problem, { exact: true })).toBeVisible()
    }

    // The end of the walk, with nothing past it
    await expect(dialog.getByText('5 of 5', { exact: true })).toBeVisible()
    await expect(dialog.getByRole('button', { name: NEXT, exact: true })).toBeDisabled()
  })

  test('wraps a message holding no space, and keeps the grade on screen beside it', async ({
    page,
  }) => {
    // A backend where Ada's first answer is one long run with no space
    await installGradingBackend(page, GROUP_SLUG, { unbrokenConversationId: 'ada-p1-1' })

    // Ada's first grade, opened
    const dialog = await openGrade(page, 'Ada', 1)

    // The grade's marks still on screen
    await expect(dialog.getByRole('group', { name: gradeCopy.panel.mark })).toBeInViewport()

    // Ada's long answer
    const message = dialog.locator(TURN_ID_ATTRIBUTE.selectorFor('ada-p1-1-answer'))

    // Which wraps inside its own box
    expect(await message.evaluate((turn) => turn.scrollWidth - turn.clientWidth)).toBe(0)
  })

  test('marks a conversation read by opening it', async ({ page }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, open on her first conversation
    const dialog = await openGrade(page, 'Ada', 1)

    // Recorded as read
    await expect.poll(() => backend.readMarks()).toEqual(['ada-p1-1'])

    // Which the toggle offers to take back
    await expect(
      dialog.getByRole('button', { name: conversationCopy.markUnread, exact: true })
    ).toBeVisible()
  })

  test('leaves the review queue showing a conversation read on the board as read', async ({
    page,
  }) => {
    // A queue holding Ada's first conversation about her first problem, unread
    const queue = await installQueueBackend(page, [
      conversationOf('ada@students.test', '2026-09-21T10:00:00Z', 'ada-p1-1'),
    ])

    // A backend serving the test group's board, installed second so the dialog reads the board's conversations
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // What the queue's card says while the conversation is unread
    const newMessage = page.getByText('+1 new', { exact: true })

    // The board
    await page.goto(BOARD_PATH)

    // Over to the queue from the menu, which keeps the page and everything it has read
    await openQueueFromMenu(page)

    // The conversation, unread on its card
    await expect(newMessage).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Back on the board
    await page.goBack()

    // Ada's first problem, which opens on her first conversation
    await cellOf(page, 'Ada', 1).click({ timeout: SETTLE_TIMEOUT_MS })

    // Recorded as read
    await expect.poll(() => backend.readMarks()).toEqual(['ada-p1-1'])

    // The dialog closed
    await page.keyboard.press('Escape')

    // Over to the queue again
    await openQueueFromMenu(page)

    // The card, back on screen
    await expect(page.getByText('ada@students.test')).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // The card's unread count gone
    await expect(newMessage).toHaveCount(0)

    // The queue read from the backend only once, so what the card says is the page's own copy
    expect(queue.pagesAsked()).toEqual([1])
  })

  test('lists a conversation started after the hand-in, marked as not counting', async ({
    page,
  }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, whose third conversation she started after handing in
    const dialog = await openGrade(page, 'Ada', 1)

    // That conversation, picked
    await dialog.getByRole('button', { name: /^Conversation 3/ }).click()

    // Which shows her answer in it
    await expect(dialog.getByText('Answer 3 by ada on p1.')).toBeVisible()

    // Listed with the two that count, and marked as the one that doesn't
    await expectOnlyNotCounting(dialog, 3, 3)
  })

  test('offers the conversation with the student beside his conversation', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Cyril's first problem, which he spoke about once
    const dialog = await openGrade(page, 'Cyril', 1)

    // The conversation with him, picked among the side tabs
    await dialog.getByRole('tab', { name: conversationCopy.tabs.feedback, exact: true }).click()

    // The thread saying when the student gets to read it
    await expect(dialog.getByText(gradeCopy.studentSeesOnceFinal)).toBeVisible()

    // His conversation with Mathilda still on screen beside the thread
    await expect(dialog.getByText('Answer 1 by cyril on p1.')).toBeVisible()
  })

  test('hands focus back to the cell of the pair the walk ended on', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, the first pair on the walk
    const dialog = await openGrade(page, 'Ada', 1)

    // One step along the walk
    await page.keyboard.press('j')

    // Onto Bruno
    await expectDialogFor(dialog, 'Bruno')

    // Another step along the walk
    await page.keyboard.press('j')

    // Onto Cyril
    await expectDialogFor(dialog, 'Cyril')

    // The dialog closed
    await page.keyboard.press('Escape')

    // Focus on Cyril's cell rather than on Ada's, which was the one clicked
    await expect(cellOf(page, 'Cyril', 1)).toBeFocused()
  })
})

test.describe("the board's address", () => {
  test('opens on the category and the grade a link names', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // A link to Dora's grade, on the competition that isn't first
    await page.goto(`${BOARD_PATH}?category=intermediate&student=dora&problem=q1`)

    // Which opens her grade, on her first conversation
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByText('Answer 1 by dora on q1.')).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
    await expectDialogFor(dialog, 'Dora')

    // The dialog closed
    await page.keyboard.press('Escape')

    // Onto the competition the link named
    await expect(page.getByRole('button', { name: /^Intermediate/ })).toHaveAttribute(
      'aria-pressed',
      'true'
    )
    await expect(page.getByRole('rowheader')).toHaveText(['Ada', 'Dora'], { useInnerText: true })

    // Whose address now names the competition alone
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?category=intermediate`)
  })

  test('lands on the conversation with the student a link names, and only from the link', async ({
    page,
  }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // A link straight into the thread about Cyril's first problem
    await page.goto(`${BOARD_PATH}?student=cyril&problem=p1&tab=feedback`)

    // The dialog the grade opens in
    const dialog = page.getByRole('dialog')

    // The tab of its thread
    const feedbackTab = dialog.getByRole('tab', {
      name: conversationCopy.tabs.feedback,
      exact: true,
    })

    // Which opens his grade on that thread
    await expect(dialog.getByText(gradeCopy.studentSeesOnceFinal)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
    await expect(feedbackTab).toHaveAttribute('aria-selected', 'true')

    // The dialog closed
    await page.keyboard.press('Escape')

    // Which leaves the bare board, the thread dropped with the grade
    await expect.poll(() => addressOf(page)).toBe(BOARD_PATH)

    // The same grade, opened again from its cell
    await cellOf(page, 'Cyril', 1).click()

    // Up on his conversation once more
    await expect(dialog.getByText('Answer 1 by cyril on p1.')).toBeVisible()

    // And off the thread, which only the link asked for
    await expect(feedbackTab).toHaveAttribute('aria-selected', 'false')
  })

  test('lands on no thread later where the grade a link names is not on the board', async ({
    page,
  }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // A link into the thread about a pair nobody spoke about
    await page.goto(`${BOARD_PATH}?student=bruno&problem=p2&tab=feedback`)

    // The board, the pair dropped from its address
    await expect(page.getByRole('rowheader').first()).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
    await expect.poll(() => addressOf(page)).toBe(BOARD_PATH)

    // Cyril's first problem, opened from its cell
    await cellOf(page, 'Cyril', 1).click()

    // The dialog the grade opens in
    const dialog = page.getByRole('dialog')

    // Up on his conversation
    await expect(dialog.getByText('Answer 1 by cyril on p1.')).toBeVisible()

    // Off the thread, which the link asked for on a pair that never opened
    await expect(
      dialog.getByRole('tab', { name: conversationCopy.tabs.feedback, exact: true })
    ).toHaveAttribute('aria-selected', 'false')
  })

  test('says what is on screen, without adding to the history', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, opened from its cell
    const dialog = await openGrade(page, 'Ada', 1)

    // How many entries the history holds with the board open
    const historyLength = await page.evaluate(() => history.length)

    // Named by the student and the problem, the competition being the first
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?student=ada&problem=p1`)

    // Her second conversation, picked
    await dialog.getByRole('button', { name: /^Conversation 2/ }).click()

    // Which shows her answer in it
    await expect(dialog.getByText('Answer 2 by ada on p1.')).toBeVisible()

    // One step along the walk
    await page.keyboard.press('j')

    // Onto Bruno
    await expectDialogFor(dialog, 'Bruno')
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?student=bruno&problem=p1`)

    // And back
    await page.keyboard.press('k')

    // Onto Ada's first conversation, where every grade opens, whichever was showing when she was left
    await expect(dialog.getByText('Answer 1 by ada on p1.')).toBeVisible()
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?student=ada&problem=p1`)

    // The dialog closed
    await page.keyboard.press('Escape')

    // Which leaves the bare board
    await expect.poll(() => addressOf(page)).toBe(BOARD_PATH)

    // The other competition
    await page.getByRole('button', { name: /^Intermediate/ }).click()

    // Named
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?category=intermediate`)

    // Every change written over the one entry rather than onto a new one
    expect(await page.evaluate(() => history.length)).toBe(historyLength)

    // Reloaded
    await page.reload()

    // Back on the competition it was showing
    await expect(page.getByRole('button', { name: /^Intermediate/ })).toHaveAttribute(
      'aria-pressed',
      'true',
      { timeout: SETTLE_TIMEOUT_MS }
    )
  })

  test('falls back to the first competition where a link names one the group does not run', async ({
    page,
  }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // A link to Ada's first problem naming a competition the group doesn't run
    await page.goto(`${BOARD_PATH}?category=advanced&student=ada&problem=p1`)

    // Which opens her grade
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByText('Answer 1 by ada on p1.')).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Whose address drops the competition, naming what is on screen
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?student=ada&problem=p1`)

    // The dialog closed
    await page.keyboard.press('Escape')

    // Over the first competition
    await expect(page.getByRole('button', { name: /^Elementary/ })).toHaveAttribute(
      'aria-pressed',
      'true'
    )
  })

  test('opens a group whose only competition runs at no level, with no level to pick', async ({
    page,
  }) => {
    // A backend serving the test group's board, its first competition alone and at no level
    await installGradingBackend(page, GROUP_SLUG, { soleCompetitionAtNoLevel: true })

    // A link to Ada's first problem naming a level, the way links into a group of several do
    await page.goto(`${BOARD_PATH}?category=elementary&student=ada&problem=p1`)

    // Which opens her grade
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByText('Answer 1 by ada on p1.')).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Whose address drops the level, naming what is on screen
    await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}?student=ada&problem=p1`)

    // The dialog closed
    await page.keyboard.press('Escape')

    // Over a board offering no level to pick
    await expect(page.getByRole('button', { name: /^Elementary/ })).toHaveCount(0)
  })

  test('opens one dialog for a link naming a grade the board walks', async ({ page }) => {
    // Every dialog the page puts up, from the first document on
    const dialogs = await countDialogs(page)

    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // A link to Ada's first problem
    await page.goto(`${BOARD_PATH}?student=ada&problem=p1`)

    // Which opens her grade
    await expect(page.getByRole('dialog').getByText('Answer 1 by ada on p1.')).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And one dialog, put up once
    expect(dialogs()).toBe(1)
  })

  // Links naming a grade the board on screen doesn't walk, and the address each leaves once the board says so
  const unwalked = [
    ['a pair nobody spoke about', 'student=bruno&problem=p2', ''],
    ['a student nobody is', 'student=nobody&problem=p1', ''],
    [
      'a pair on another competition',
      'category=intermediate&student=ada&problem=p1',
      '?category=intermediate',
    ],
  ] as const

  // One test per link
  for (const [label, query, settled] of unwalked) {
    test(`opens nothing for ${label}`, async ({ page }) => {
      // Every dialog the page puts up, from the first document on
      const dialogs = await countDialogs(page)

      // A backend serving the test group's board
      await installGradingBackend(page, GROUP_SLUG)

      // The link
      await page.goto(`${BOARD_PATH}?${query}`)

      // The board, once it has arrived
      await expect(page.getByRole('rowheader').first()).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

      // Its address, the grade dropped
      await expect.poll(() => addressOf(page)).toBe(`${BOARD_PATH}${settled}`)

      // And no dialog, not even for a moment
      expect(dialogs()).toBe(0)
    })
  }
})

test.describe("the AI's suggestion", () => {
  test('reads beside the grade, its scheme behind a button', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, which the AI suggested something on
    const dialog = await openGrade(page, 'Ada', 1)

    // The suggestion, picked among the side tabs
    await dialog.getByRole('tab', { name: conversationCopy.tabs.ai, exact: true }).click()

    // The mark it comes to, with the part from Mathilda
    await expect(
      dialog.getByText(
        proposalCopy.suggests
          .replace('{mark}', String(PROPOSAL.mark))
          .replace('{help}', String(PROPOSAL.help))
      )
    ).toBeVisible()

    // What it says about the solution and about Mathilda
    await expect(dialog.getByText(PROPOSAL.summary)).toBeVisible()
    await expect(dialog.getByText(PROPOSAL.missing[0].text)).toBeVisible()
    await expect(dialog.getByText(PROPOSAL.needsDecision!)).toBeVisible()
    await expect(dialog.getByText(PROPOSAL.feedbackIdeas!)).toBeVisible()
    await expect(dialog.getByText(PROPOSAL.remarks[0].text)).toBeVisible()

    // The remark headed in the graders' words for it, among the suggestion's own
    await expect(
      dialog
        .getByRole('tabpanel', { name: conversationCopy.tabs.ai })
        .getByText(conversationCopy.notes.categories.gaveAway, { exact: true })
    ).toBeVisible()

    // The scheme it graded by, not on the tab itself
    await expect(dialog.getByText('One for the parity.')).toBeHidden()

    // The scheme's date, beside its button
    await expect(dialog.getByText(/^Updated 9\/21\/26/)).toBeVisible()

    // The scheme's own window
    await dialog.getByRole('button', { name: proposalCopy.scheme, exact: true }).click()
    const schemeWindow = page.getByRole('dialog', { name: proposalCopy.scheme })

    // The scheme it graded by
    await expect(schemeWindow.getByText('One for the parity.')).toBeVisible()

    // Nothing to switch between, the scheme not having changed
    await expect(schemeWindow.getByRole('radio')).toHaveCount(0)

    // The window shut from the keyboard
    await page.keyboard.press('Escape')

    // The grade left open under it
    await expect(schemeWindow).toBeHidden()
    await expect(dialog.getByText(PROPOSAL.summary)).toBeVisible()
  })

  test('shows a scheme changed since as it was, as it is and by its changed words, flagging it until opened', async ({
    page,
  }) => {
    // A backend whose scheme for Ada's first problem had a word changed since
    await installGradingBackend(page, GROUP_SLUG, {
      newerScheme: {
        text: 'Two points for the pair.\nOne for the oddness.',
        since: '2026-09-23T10:00:00Z',
      },
    })

    // Ada's first problem
    const dialog = await openGrade(page, 'Ada', 1)

    // The suggestion, picked among the side tabs
    const suggestionTab = dialog.getByRole('tab', { name: conversationCopy.tabs.ai, exact: true })
    await suggestionTab.click()

    // The change, flagged beside the button
    const note = dialog.getByText(/^Changed 9\/23\/26.*after this suggestion$/)
    const flagged = /text-warning-light/
    await expect(note).toHaveClass(flagged)

    // The scheme's own window
    await dialog.getByRole('button', { name: proposalCopy.scheme, exact: true }).click()
    const schemeWindow = page.getByRole('dialog', { name: proposalCopy.scheme })

    // Opened on the scheme graded by
    await expect(schemeWindow.getByText('One for the parity.')).toBeVisible()

    // The scheme as it reads now, picked
    await schemeWindow.getByRole('radio', { name: proposalCopy.schemeLatest }).click()

    // Its new line, written out
    await expect(schemeWindow.getByText('One for the oddness.')).toBeVisible()

    // What differs between the two
    await schemeWindow.getByRole('radio', { name: proposalCopy.schemeChanges }).click()

    // The old word struck out and the new one marked
    await expect(schemeWindow.getByRole('deletion')).toHaveText('parity')
    await expect(schemeWindow.getByRole('insertion')).toHaveText('oddness')

    // The line which stayed, left out
    await expect(schemeWindow.getByText('Two points for the pair.')).toBeHidden()

    // The window shut from the keyboard
    await page.keyboard.press('Escape')

    // Gone, leaving the note beside the button
    await expect(schemeWindow).toBeHidden()

    // The change no longer flagged
    await expect(note).not.toHaveClass(flagged)

    // The page loaded afresh, on the same grade
    await page.reload()

    // The suggestion picked again
    await suggestionTab.click()

    // Still not flagged
    await expect(note).toBeVisible()
    await expect(note).not.toHaveClass(flagged)
  })

  test('jumps to a linked message, in another conversation too, and again once scrolled away', async ({
    page,
  }) => {
    // A backend whose second conversation of Ada's runs long
    await installGradingBackend(page, GROUP_SLUG, { longConversationId: 'ada-p1-2' })

    // Ada's first problem, open on her first conversation
    const dialog = await openGrade(page, 'Ada', 1)

    // The suggestion, picked
    await dialog.getByRole('tab', { name: conversationCopy.tabs.ai, exact: true }).click()

    // A link to a reply late in the second conversation
    const replyLink = dialog.getByRole('button', {
      name: 'Conversation 2 Reply 19',
      exact: true,
    })

    // Followed
    await replyLink.click()

    // The reply, on screen and ringed
    const reply = dialog.locator(TURN_ID_ATTRIBUTE.selectorFor(LATE_REPLY_ID))
    await expect(reply).toBeInViewport()
    await expect(reply).not.toHaveCSS('box-shadow', 'none')

    // Scrolled off, to the conversation's start
    await dialog.getByText('Turn 1.').scrollIntoViewIfNeeded()
    await expect(reply).not.toBeInViewport()

    // The same link again
    await replyLink.click()

    // Back on screen
    await expect(reply).toBeInViewport()

    // A link to a message of hers in the first conversation
    await dialog.getByRole('button', { name: 'Conversation 1 Message 2', exact: true }).click()

    // Which shows that conversation, at the message
    const followUp = dialog.locator(TURN_ID_ATTRIBUTE.selectorFor(FOLLOW_UP_ID))
    await expect(followUp).toBeInViewport()
    await expect(followUp).not.toHaveCSS('box-shadow', 'none')

    // Under the notes, where a ring names the reply a note is about, the jump is over
    await dialog.getByRole('tab', { name: new RegExp(`^${conversationCopy.notes.tab}`) }).click()
    await expect(followUp).toHaveCSS('box-shadow', 'none')

    // And it stays over once the notes are left
    await dialog.getByRole('tab', { name: conversationCopy.tabs.grade, exact: true }).click()
    await expect(followUp).toHaveCSS('box-shadow', 'none')
  })

  test('shows the grade on a solution it suggested nothing on', async ({ page }) => {
    // A phone, where a pick of a part that is gone would leave the transcript showing
    await page.setViewportSize({ width: 390, height: 844 })

    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, open on her conversation
    const dialog = await openCell(page, 'Ada', 1)

    // The suggestion, picked
    const suggestionTab = dialog.getByRole('tab', {
      name: conversationCopy.tabs.ai,
      exact: true,
    })
    await suggestionTab.click({ timeout: SETTLE_TIMEOUT_MS })

    // On to Bruno, whose solution it suggested nothing on
    await page.keyboard.press('j')
    await expectDialogFor(dialog, 'Bruno')

    // The grade, with no tab of suggestions left
    await expect(
      dialog.getByRole('tab', { name: conversationCopy.tabs.grade, exact: true })
    ).toHaveAttribute('aria-selected', 'true')
    await expect(suggestionTab).toHaveCount(0)

    // Back to Ada, whose suggestion is picked again
    await page.keyboard.press('k')
    await expectDialogFor(dialog, 'Ada')
    await expect(suggestionTab).toHaveAttribute('aria-selected', 'true')
  })

  test('lands on the transcript from a link where each part is a tab', async ({ page }) => {
    // A short phone, where the message linked sits below the fold
    await page.setViewportSize({ width: 390, height: 500 })

    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, open on her conversation
    const dialog = await openCell(page, 'Ada', 1)

    // The suggestion, picked, which hides the transcript
    await dialog
      .getByRole('tab', { name: conversationCopy.tabs.ai, exact: true })
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // On to Bruno and back, so Ada's transcript is drawn anew while hidden
    await page.keyboard.press('j')
    await expectDialogFor(dialog, 'Bruno')
    await page.keyboard.press('k')
    await expectDialogFor(dialog, 'Ada')

    // A link to a message of hers, followed
    await dialog.getByRole('button', { name: 'Conversation 1 Message 2', exact: true }).click()

    // The transcript's tab
    const transcriptTab = dialog.getByRole('tab', {
      name: new RegExp(`^${conversationCopy.tabs.conversation}`),
    })

    // Picked, and holding the focus the link had
    await expect(transcriptTab).toHaveAttribute('aria-selected', 'true')
    await expect(transcriptTab).toBeFocused()

    // The message, on screen and ringed
    const followUp = dialog.locator(TURN_ID_ATTRIBUTE.selectorFor(FOLLOW_UP_ID))
    await expect(followUp).toBeInViewport()
    await expect(followUp).not.toHaveCSS('box-shadow', 'none')
  })
})

test.describe('a grade', () => {
  test('sends only what each click changes', async ({ page }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem, which nobody has graded
    const dialog = await openGrade(page, 'Ada', 1)

    // Its controls
    const marks = dialog.getByRole('group', { name: gradeCopy.panel.mark })
    const help = dialog.getByRole('group', { name: gradeCopy.panel.help })
    const makeFinal = dialog.getByRole('button', { name: gradeCopy.panel.makeFinal })

    // Nothing to be final about before there is a mark
    await expect(makeFinal).toBeDisabled()

    // A 5
    await marks.getByRole('button', { name: '5', exact: true }).click()

    // 3 of it from Mathilda
    await help.getByRole('button', { name: '3', exact: true }).click()

    // Lowered under the help
    await marks.getByRole('button', { name: '2', exact: true }).click()

    // Which pulls the help down with it
    await expect(help.getByRole('button', { name: '2', exact: true })).toHaveAttribute(
      'aria-pressed',
      'true'
    )

    // Asked to be made final
    await makeFinal.click()

    // Confirmed
    await page
      .getByRole('dialog', { name: gradeCopy.panel.finalConfirmTitle })
      .getByRole('button', { name: gradeCopy.panel.makeFinal })
      .click()

    // Which the panel shows in place of the press
    await expect(dialog.getByText(gradeCopy.panel.final, { exact: true })).toBeVisible()
    await expect(makeFinal).toHaveCount(0)

    // The dialog closed
    await page.keyboard.press('Escape')

    // Which the board shows as 2 less half of 2
    await expect(cellOf(page, 'Ada', 1)).toHaveText('1')

    // Opened again
    await cellOf(page, 'Ada', 1).click()

    // The chosen mark clicked again, which a final grade keeps
    await marks.getByRole('button', { name: '2', exact: true }).click()

    // Then corrected to a 4
    await marks.getByRole('button', { name: '4', exact: true }).click()

    // Still final
    await expect(dialog.getByText(gradeCopy.panel.final, { exact: true })).toBeVisible()

    // Every click sent exactly what it moved, the one on the kept mark nothing
    await expect
      .poll(() => backend.changes())
      .toEqual([
        { pair: 'ada|p1', change: { mark: { value: 5 } } },
        { pair: 'ada|p1', change: { help: 3 } },
        { pair: 'ada|p1', change: { mark: { value: 2 }, help: 2 } },
        { pair: 'ada|p1', change: { isFinal: true } },
        { pair: 'ada|p1', change: { mark: { value: 4 } } },
      ])
  })

  test('keeps focus on the grade once it is made final from the keyboard', async ({ page }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Ada's second problem, pre-graded a 4
    const dialog = await openGrade(page, 'Ada', 2)

    // The press, focused
    await dialog.getByRole('button', { name: gradeCopy.panel.makeFinal }).focus()

    // And Enter pressed on it
    await page.keyboard.press('Enter')

    // The question's confirm button, focused
    await page
      .getByRole('dialog', { name: gradeCopy.panel.finalConfirmTitle })
      .getByRole('button', { name: gradeCopy.panel.makeFinal })
      .focus()

    // And Enter pressed on it
    await page.keyboard.press('Enter')

    // Focus where the press stood, which now says the grade is final
    await expect(page.locator(':focus')).toHaveText(gradeCopy.panel.final)

    // Sent once
    await expect
      .poll(() => backend.changes())
      .toEqual([{ pair: 'ada|p2', change: { isFinal: true } }])
  })

  test('shows a change at once, and puts back what the server holds when it refuses', async ({
    page,
  }) => {
    // A backend refusing any help of 4
    const backend = await installGradingBackend(page, GROUP_SLUG, {
      refuses: (change) => change.help === 4,
    })

    // Ada's first problem
    const dialog = await openGrade(page, 'Ada', 1)

    // Its mark and help
    const marks = dialog.getByRole('group', { name: gradeCopy.panel.mark })
    const help = dialog.getByRole('group', { name: gradeCopy.panel.help })

    // A 5
    await marks.getByRole('button', { name: '5', exact: true }).click()

    // Which the server takes before anything is held
    await expect.poll(() => backend.changes().length).toBe(1)

    // The server holds its answer to what comes next
    const release = backend.hold()

    // 4 of it from Mathilda
    await help.getByRole('button', { name: '4', exact: true }).click()

    // On screen while the server still thinks it over
    await expect(help.getByRole('button', { name: '4', exact: true })).toHaveAttribute(
      'aria-pressed',
      'true'
    )

    // Refused
    release()

    // Said so, the help back at what the server holds, and the mark left where it landed
    await expect(page.getByText(messages.apiErrors.HostedGradeValue)).toBeVisible()
    await expect(help.getByRole('button', { name: '0', exact: true })).toHaveAttribute(
      'aria-pressed',
      'true'
    )
    await expect(marks.getByRole('button', { name: '5', exact: true })).toHaveAttribute(
      'aria-pressed',
      'true'
    )
  })

  test('saves its comment once the grader moves off it, and an untouched one never', async ({
    page,
  }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // Ada's first problem
    const dialog = await openGrade(page, 'Ada', 1)

    // The comment field
    const comment = dialog.getByRole('textbox', { name: gradeCopy.panel.comment })

    // Written, which sends nothing yet
    await comment.fill('Check the case n = 1.')

    // Stepped on with the button, which leaves the field first and then the pair
    await dialog.getByRole('button', { name: NEXT, exact: true }).click()

    // Onto Bruno
    await expectDialogFor(dialog, 'Bruno')

    // Bruno's comment left alone, and stepped on again
    await page.keyboard.press('j')

    // Onto Cyril
    await expectDialogFor(dialog, 'Cyril')

    // Cyril's written
    await comment.fill('Nothing to grade yet.')

    // The dialog closed straight out of the field
    await comment.press('Escape')

    // And gone
    await expect(dialog).toBeHidden()

    // Each written comment arrived once, and the one left alone never did
    await expect
      .poll(() => backend.changes())
      .toEqual([
        { pair: 'ada|p1', change: { internalComment: 'Check the case n = 1.' } },
        { pair: 'cyril|p1', change: { internalComment: 'Nothing to grade yet.' } },
      ])
  })

  test('sends a refused comment again once the grader next moves off it', async ({ page }) => {
    // Whether the backend has turned a comment down yet
    let hasRefusedComment = false

    // A backend refusing the first comment it is sent and taking every other change
    const backend = await installGradingBackend(page, GROUP_SLUG, {
      refuses: (change) => {
        // Anything but a comment, and any comment after the first, is taken
        if (change.internalComment === undefined || hasRefusedComment) return false

        // Noted, so that no later comment is turned down
        hasRefusedComment = true

        // And this one refused
        return true
      },
    })

    // Ada's first problem
    const dialog = await openGrade(page, 'Ada', 1)

    // The comment field
    const comment = dialog.getByRole('textbox', { name: gradeCopy.panel.comment })

    // Written
    await comment.fill('Check the case n = 1.')

    // And left
    await comment.blur()

    // Which the server refuses
    await expect(page.getByText(messages.apiErrors.HostedGradeValue)).toBeVisible()

    // Entered and left again without a change
    await comment.focus()
    await comment.blur()

    // Which sends it a second time
    await expect
      .poll(() => backend.changes())
      .toEqual([
        { pair: 'ada|p1', change: { internalComment: 'Check the case n = 1.' } },
        { pair: 'ada|p1', change: { internalComment: 'Check the case n = 1.' } },
      ])
  })
})

test.describe('a round still running', () => {
  test('marks who is still solving and who can still comment, and leaves their marks out of a column made final', async ({
    page,
  }) => {
    // The instant the test starts at
    const now = Date.now()

    // When Cyril's clock runs out, an hour and a half from now
    const cyrilsClockEnds = now + 90 * MINUTE_MS

    // When Ada's half hour of commenting closes, ten minutes from now
    const adasCommentingCloses = now + 10 * MINUTE_MS

    // A backend serving the test group's board, Cyril half an hour into his clock and Ada handed in twenty minutes ago
    const backend = await installGradingBackend(page, GROUP_SLUG, {
      clocks: {
        cyril: {
          startedAt: new Date(now - 30 * MINUTE_MS).toISOString(),
          finishedAt: null,
          notesCloseAt: new Date(cyrilsClockEnds + 30 * MINUTE_MS).toISOString(),
        },
        ada: {
          startedAt: new Date(now - 60 * MINUTE_MS).toISOString(),
          finishedAt: new Date(now - 20 * MINUTE_MS).toISOString(),
          notesCloseAt: new Date(adasCommentingCloses).toISOString(),
        },
      },
    })

    // Zora, long done, pre-graded on the second problem too
    backend.enter('Zora', 'p2', 5)

    // The board, opened
    await page.goto(BOARD_PATH)

    // The clock after Cyril's name
    const cyrilsClock = page
      .getByRole('rowheader', { name: 'Cyril' })
      .getByRole('button', { name: copy.run.solving.label })

    // Pointed at
    await cyrilsClock.hover({ timeout: SETTLE_TIMEOUT_MS })

    // Saying when it runs out
    await expect(cyrilsClock).toHaveAccessibleDescription(
      copy.run.solving.until.replace('{time}', clockTime(cyrilsClockEnds))
    )

    // The pen after Ada's
    const adasPen = page
      .getByRole('rowheader', { name: 'Ada' })
      .getByRole('button', { name: copy.run.noteOpen.label })

    // Pointed at
    await adasPen.hover()

    // Saying when her commenting closes
    await expect(adasPen).toHaveAccessibleDescription(
      copy.run.noteOpen.until.replace('{time}', clockTime(adasCommentingCloses))
    )

    // Nothing after Bruno's, long done
    await expect(page.getByRole('rowheader', { name: 'Bruno' }).getByRole('button')).toHaveCount(0)

    // Cyril's second problem, opened
    await cellOf(page, 'Cyril', 2).click()

    // The dialog the grade opens in
    const dialog = page.getByRole('dialog')

    // The same clock after his name in the dialog
    await expect(dialog.getByRole('button', { name: copy.run.solving.label })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // A 3 for him, beside Ada's pre-graded 4 and Zora's 5
    await dialog
      .getByRole('group', { name: gradeCopy.panel.mark })
      .getByRole('button', { name: '3', exact: true })
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // Which cannot be made final while he is still solving
    await expect(dialog.getByRole('button', { name: gradeCopy.panel.makeFinal })).toBeDisabled()

    // The dialog closed
    await page.keyboard.press('Escape')

    // The column, offering only Zora's mark, asked to be made final
    await page.getByRole('button', { name: 'Make 1 mark on P2 final' }).click()

    // The question
    const question = page.getByRole('dialog')

    // Saying who sees their mark, and counting Cyril, still solving, and Ada, still commenting, as waiting
    await expect(question).toContainText('1 student will see their mark on P2.')
    await expect(question).toContainText(
      '2 more students with a mark are still solving or commenting, so their marks wait.'
    )
  })

  test("opens a grade's Final the moment the student can no longer comment", async ({ page }) => {
    // The clock under the test's hand, so the student's commenting closes when the test says
    await page.clock.install()

    // The instant the test starts at
    const now = Date.now()

    // When Ada's commenting closes, a minute from now
    const adasCommentingCloses = now + MINUTE_MS

    // A backend serving the test group's board, Ada handed in twenty minutes ago
    await installGradingBackend(page, GROUP_SLUG, {
      clocks: {
        ada: {
          startedAt: new Date(now - 60 * MINUTE_MS).toISOString(),
          finishedAt: new Date(now - 20 * MINUTE_MS).toISOString(),
          notesCloseAt: new Date(adasCommentingCloses).toISOString(),
        },
      },
    })

    // Her second problem, pre-graded a 4
    const dialog = await openGrade(page, 'Ada', 2)

    // The press making it final
    const makeFinal = dialog.getByRole('button', { name: gradeCopy.panel.makeFinal })

    // When it opens, as the panel writes it
    const opensAt = gradeCopy.panel.finalOpensAt.replace(
      '{time}',
      clockDateTime(adasCommentingCloses)
    )

    // Shut while she can still comment, saying when it opens
    await expect(makeFinal).toBeDisabled({ timeout: SETTLE_TIMEOUT_MS })
    await expect(dialog.getByText(opensAt)).toBeVisible()

    // Her commenting over, the dialog still open
    await page.clock.fastForward('01:01')

    // The press open, with nothing left to wait for
    await expect(makeFinal).toBeEnabled()
    await expect(dialog.getByText(opensAt)).toHaveCount(0)
  })

  test('shows a student who writes for the first time without a reload', async ({ page }) => {
    // The clock under the test's hand, so the next read comes when the test says
    await page.clock.install()

    // A backend serving the test group's board, Cyril on his two-hour clock from now with half an hour of commenting
    // after it, which keeps the board read again
    const backend = await installGradingBackend(page, GROUP_SLUG, {
      clocks: {
        cyril: {
          startedAt: new Date().toISOString(),
          finishedAt: null,
          notesCloseAt: new Date(Date.now() + 150 * MINUTE_MS).toISOString(),
        },
      },
    })

    // The board, opened
    await page.goto(BOARD_PATH)

    // Every student on it so far
    await expect(page.getByRole('rowheader')).toHaveText(['Ada', 'Bruno', 'Cyril'], {
      useInnerText: true,
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Zora writes about the first problem for the first time
    backend.enter('Zora', 'p1')

    // Long enough for the board to be read again
    await page.clock.fastForward('00:31')

    // Once the read has landed, the way to show her offered
    await expect(page.getByRole('button', { name: copy.showWhatsNew })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
  })
})

test.describe('a column made final', () => {
  test('makes every mark in the column final once the grader confirms', async ({ page }) => {
    // A backend serving the test group's board
    const backend = await installGradingBackend(page, GROUP_SLUG)

    // The board
    await page.goto(BOARD_PATH)

    // The second problem's column, holding Ada's pre-graded mark beside Cyril's missing one
    const column = page.getByRole('button', { name: 'Make 1 mark on P2 final' })

    // Asked about
    await column.click({ timeout: SETTLE_TIMEOUT_MS })

    // The question
    const dialog = page.getByRole('dialog')

    // Saying who sees their mark and who is left out
    await expect(dialog).toContainText(
      '1 student will see their mark on P2. 1 student without a mark is left out.'
    )

    // Confirmed
    await dialog.getByRole('button', { name: copy.finalize.confirm }).click()

    // Ada's mark final
    await expect(cellOf(page, 'Ada', 2).getByLabel(copy.grid.final)).toBeVisible()

    // Nothing left in the column to make final
    await expect(column).toHaveCount(0)

    // Sent once, naming Ada alone
    await expect.poll(() => backend.finals()).toEqual([{ problemId: 'p2', userIds: ['ada'] }])
  })

  test('hands focus back to the column once it is made final', async ({ page }) => {
    // A backend serving the test group's board
    await installGradingBackend(page, GROUP_SLUG)

    // The board
    await page.goto(BOARD_PATH)

    // The second problem's column, reached from the keyboard
    await page
      .getByRole('button', { name: 'Make 1 mark on P2 final' })
      .focus({ timeout: SETTLE_TIMEOUT_MS })

    // Asked about
    await page.keyboard.press('Enter')

    // Confirmed from the keyboard
    await page.getByRole('dialog').getByRole('button', { name: copy.finalize.confirm }).focus()
    await page.keyboard.press('Enter')

    // Focus on the column's cell under the board, its button gone
    await expect(page.getByRole('row').last().getByRole('cell').nth(2)).toBeFocused()
  })

  test('shows the column final at once, and puts it back when the server fails', async ({
    page,
  }) => {
    // A backend failing every request to make grades final
    const backend = await installGradingBackend(page, GROUP_SLUG, { failsFinals: true })

    // The board
    await page.goto(BOARD_PATH)

    // The second problem's column
    const column = page.getByRole('button', { name: 'Make 1 mark on P2 final' })

    // Asked about
    await column.click({ timeout: SETTLE_TIMEOUT_MS })

    // The server holds its answer to what comes next
    const release = backend.hold()

    // Confirmed
    await page.getByRole('dialog').getByRole('button', { name: copy.finalize.confirm }).click()

    // Ada's mark final while the server still thinks it over
    await expect(cellOf(page, 'Ada', 2).getByLabel(copy.grid.final)).toBeVisible()

    // Failed
    release()

    // Said so, Ada's mark back to pre-graded, and the column's button back
    await expect(page.getByText(gradeCopy.finalizeFailed)).toBeVisible()
    await expect(cellOf(page, 'Ada', 2).getByLabel(copy.grid.final)).toHaveCount(0)
    await expect(column).toBeVisible()
  })
})
