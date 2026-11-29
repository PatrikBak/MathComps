import type { Locator, Page, Request } from '@playwright/test'
import { createTranslator } from 'next-intl'

import type { CommentDto } from '@/components/features/comments/services/comment-api-types'
import { MATHILDA_NAME } from '@/constants/mathilda'
import { STEP_KEYS } from '@/hooks/use-step-hotkeys'

import messages from '../messages/en.json'
import { type AnswerGate, gateReads } from './support/answer-gate'
import { BACKEND_ORIGIN } from './support/backend-routes'
import { sendComment, stubNamedReader, threadKey } from './support/comments'
import {
  actionsCopy,
  chatCopy,
  closeChat,
  SELECTION_PATH,
  sendTurn,
  transcriptOf,
} from './support/competitions'
import { installHostedBackend, SESSION_LIST_ADDRESS } from './support/hosted-backend'
import { SCRIPTED_REPLIES } from './support/hosted-backend-content'
import { isKeptInStorage, selectedTab } from './support/interaction'
import {
  ARGUED,
  ARGUED_EARLIER,
  ARGUED_FIRST,
  BILINGUAL,
  cardOf,
  CONVERSATION_ENDPOINT,
  EARLIER,
  FIRST_OF_TWO,
  headingOf,
  LANDING_WINDOW_MS,
  OPENED,
  OPENED_ADDRESS,
  OPENED_COMMENT,
  openPool,
  POOL_ADDRESS,
  RECENT,
  REFERENCE,
  rememberedSelection,
  REVIEWER,
  REVISION,
  selectionCopy,
  selectionText,
  stubSelection,
  tabRowOn,
  untilSelectionReadAgain,
} from './support/problem-selection'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'
import { countDialogs } from './support/watchers'

/** What a reviewer writes into {@link OPENED}'s discussion while a test watches. */
const NEW_COMMENT = 'Too long for the elementary paper as it stands.'

/** A reply a reviewer is part-way through in {@link OPENED}'s discussion. */
const REPLY_DRAFT = 'Agreed, though the bound wants a line of proof.'

/** What another reviewer writes into {@link OPENED}'s discussion while the pool is open on this one's screen. */
const LATER_COMMENT: CommentDto = {
  ...OPENED_COMMENT,
  id: '00000000-0000-4000-8000-d00000000002',
  content: 'Could go in as I3 as well.',
  createdAt: '2026-09-29T09:00:00.000Z',
}

/** What the discussion's copy says. */
const commentsCopy = messages.comments

/** A function which fills the conversation dialog's copy with numbers and names, the way the page does. */
const conversationText = createTranslator({
  locale: 'en',
  messages,
  namespace: 'conversationReview',
})

/**
 * The box a new comment in a problem's discussion is written in.
 *
 * @param page - The page.
 *
 * @returns The box.
 */
function newCommentBox(page: Page) {
  // Named by what it says before anything is written in it
  return page.getByPlaceholder(selectionCopy.comments.placeholder)
}

/**
 * The box the open reply is written in.
 *
 * @param page - The page.
 *
 * @returns The box.
 */
function replyBox(page: Page) {
  // Named by what it says before anything is written in it
  return page.getByPlaceholder(commentsCopy.replyPlaceholder)
}

/**
 * Whether a call sends a comment or a reply into a discussion.
 *
 * @param request - The call.
 *
 * @returns Whether it sends one.
 */
function isCommentSend(request: Request): boolean {
  // A write to the discussions' own address, which the comment counts' address only starts with
  return request.method() === 'POST' && new URL(request.url()).pathname.endsWith('/comments')
}

/**
 * Sends what a box holds and goes back to the pool before the backend answers, letting the answer through only once
 * the discussion is off screen, and waits for the page to have taken that answer in.
 *
 * @param page - The page.
 * @param box - The box holding what is sent.
 * @param discussion - The gate in front of every call into the discussion.
 */
async function sendThenLeave(page: Page, box: Locator, discussion: AnswerGate): Promise<void> {
  // What is sent, which the page keeps as a draft until the send goes through
  const draft = await box.inputValue()

  // Every answer from the discussion held from here
  const release = discussion.hold()

  // The send, once it goes out
  const sent = page.waitForRequest(isCommentSend)

  // The answer to it, once it lands
  const answered = page.waitForResponse((response) => isCommentSend(response.request()))

  // Sent from the keyboard
  await box.press('Meta+Enter')

  // Out, and waiting on its answer
  await sent

  // Back to the pool by the link on the problem's page
  await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

  // The discussion gone from the screen
  await expect(box).toHaveCount(0)

  // The answer let through
  release()

  // And landed
  await answered

  // Taken in by the page too, which forgets the kept draft once the answer says the send went through
  await expect.poll(() => isKeptInStorage(page, draft), { timeout: SETTLE_TIMEOUT_MS }).toBe(false)
}

/**
 * The rows of the conversations listed under a problem, one per conversation.
 *
 * @param page - The page.
 *
 * @returns The rows.
 */
function conversationRows(page: Page) {
  // The buttons in the panel showing, each opening one conversation
  return page.getByRole('tabpanel').getByRole('button')
}

/**
 * Opens Mathilda on {@link BILINGUAL}, which nobody has talked to her about yet, and waits until the chat has
 * read that.
 *
 * @param page - The page.
 *
 * @returns The gate in front of every later read of the problem's conversations, open until the test holds it.
 */
async function openMathildaOnBilingual(page: Page): Promise<AnswerGate> {
  // The backend the chat talks to, which keeps what is said to Mathilda
  const chat = await installHostedBackend(page, 'ready')

  // A reviewer whose selection holds a pool of problems
  await stubSelection(page, 'selection', rememberedSelection(chat))

  // What every read of a problem's conversations waits at
  const history = await gateReads(page, SESSION_LIST_ADDRESS)

  // The problem, solved in English
  await page.goto(`${SELECTION_PATH}?problem=${BILINGUAL.id}`)

  // The read the chat opens with
  const firstRead = page.waitForResponse(SESSION_LIST_ADDRESS)

  // A conversation with her, opened
  await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

  // Once it has found none held yet
  await firstRead

  // The gate, for the test to hold
  return history
}

/**
 * The backend's memory every selection test starts from, the comment under {@link OPENED} already seen, so the
 * problem's comment count reads plain.
 *
 * @returns The memory.
 */
function openedCommentSeen(): ReturnType<typeof rememberedSelection> {
  // The memory every selection test starts from
  const memory = rememberedSelection(null)

  // The comment under the opened problem, seen
  memory.seen.marks.set(threadKey('Proposal', OPENED.id), OPENED_COMMENT.createdAt)

  // The memory
  return memory
}

test.describe('what reviewers said about a problem', () => {
  test('counts the conversations and comments on each card, the comments row opening its tab and taking the focus back', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems, one of them argued and discussed, the comment under it
    // already seen
    await stubSelection(page, 'selection', openedCommentSeen())

    // The pool, every card drawn
    await openPool(page)

    // The conversations held with Mathilda about a problem, counted on its card
    await expect(tabRowOn(cardOf(page, OPENED), 'conversations', 2)).toBeVisible()

    // The card's row for the comments under it, counting them
    const commentsRow = tabRowOn(cardOf(page, OPENED), 'comments', 1)

    // Shown too
    await expect(commentsRow).toBeVisible()

    // A problem nobody has said anything about, its rows counting nothing
    await expect(tabRowOn(cardOf(page, BILINGUAL), 'conversations', 0)).toBeVisible()
    await expect(tabRowOn(cardOf(page, BILINGUAL), 'comments', 0)).toBeVisible()

    // The comments row, followed
    await commentsRow.click()

    // Onto the problem's discussion, named in the address
    await expect(page).toHaveURL(`${OPENED_ADDRESS}&tab=comments`)

    // Its tab, the one selected
    await expect(selectedTab(page, selectionCopy.detail.tabsLabel)).toContainText(
      selectionCopy.detail.commentsTab
    )

    // With what was said in it
    await expect(page.getByRole('tabpanel')).toContainText(OPENED_COMMENT.content)

    // The left arrow
    await page.keyboard.press('ArrowLeft')

    // The pool back, focus back on the row the problem was opened from
    await expect(commentsRow).toBeFocused()
  })

  test('counts a comment another reviewer writes while the pool is open, on the card and over the discussion', async ({
    page,
  }) => {
    // The clock under the test's hand, so the next read comes when the test says
    await page.clock.install()

    // What the backend keeps, which another reviewer is about to add to, the comment under the discussed problem
    // already seen
    const memory = openedCommentSeen()

    // A reviewer whose selection holds a pool of problems, one of them discussed
    await stubSelection(page, 'selection', memory)

    // The pool, every card drawn
    await openPool(page)

    // The discussed problem's card, counting the one comment
    await expect(tabRowOn(cardOf(page, OPENED), 'comments', 1)).toBeVisible()

    // Another reviewer's comment under the discussed problem, written somewhere else
    memory.discussions.set(threadKey('Proposal', OPENED.id), [OPENED_COMMENT, LATER_COMMENT])

    // Long enough for what is on screen to be read again
    await page.clock.fastForward('00:31')

    // The card's comments row, counting both, the later one new to the reader
    const commentsRow = tabRowOn(cardOf(page, OPENED), 'comments', 2, true)

    // Once the read has landed
    await expect(commentsRow).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Followed onto the discussion
    await commentsRow.click()

    // The discussion, holding the later comment
    await expect(page.getByRole('tabpanel')).toContainText(LATER_COMMENT.content)

    // The discussion's tab, counting both
    await expect(selectedTab(page, selectionCopy.detail.tabsLabel)).toHaveText(
      new RegExp(`${selectionCopy.detail.commentsTab}\\s*2$`)
    )
  })

  test('opens a problem on its discussion, and names a tab picked in the address without a step of its own', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems
    await stubSelection(page, 'selection')

    // The pool, every card drawn
    await openPool(page)

    // A problem, opened by its name
    await cardOf(page, OPENED).getByRole('link', { name: OPENED.title }).click()

    // On its discussion
    await expect(selectedTab(page, selectionCopy.detail.tabsLabel)).toContainText(
      selectionCopy.detail.commentsTab
    )

    // Its conversations, picked
    await page.getByRole('tab', { name: selectionCopy.detail.conversationsTab }).click()

    // Named in the address, so a link copied now opens on it
    await expect(page).toHaveURL(`${OPENED_ADDRESS}&tab=conversations`)

    // Back
    await page.goBack()

    // Onto the pool, the tab having taken no step in history of its own
    await expect(page).toHaveURL(POOL_ADDRESS)

    // Forward
    await page.goForward()

    // Onto the problem's conversations again
    await expect(selectedTab(page, selectionCopy.detail.tabsLabel)).toContainText(
      selectionCopy.detail.conversationsTab
    )
  })

  test('opens a link naming a tab the page does not have on the discussion', async ({ page }) => {
    // A reviewer whose selection holds a pool of problems
    await stubSelection(page, 'selection')

    // A link naming a tab the page does not have
    await page.goto(`${OPENED_ADDRESS}&tab=history`)

    // Opened on the discussion
    await expect(selectedTab(page, selectionCopy.detail.tabsLabel)).toContainText(
      selectionCopy.detail.commentsTab,
      { timeout: SETTLE_TIMEOUT_MS }
    )
  })

  test('opens the conversation a link names, the address following every move to another and letting it go on close', async ({
    page,
  }) => {
    // What the backend keeps
    const memory = rememberedSelection(null)

    // The reviewer's first conversation about the problem kept too, so the most recent one has a next
    memory.conversations.push(FIRST_OF_TWO)

    // A reviewer whose selection holds a pool of problems, one of them argued three times
    await stubSelection(page, 'selection', memory)

    // A link to the problem's most recent conversation, as a colleague would paste it
    await page.goto(`${OPENED_ADDRESS}&conversation=${RECENT.id}`)

    // The conversation open over the problem, named by who held it
    const dialog = page.getByRole('dialog', {
      name: conversationText('dialogTitleFor', { author: REVIEWER }),
    })

    // Saying what was argued in it
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // The next one along
    await dialog.getByRole('button', { name: conversationText('next') }).click()

    // Saying what the reviewer argued then
    await expect(transcriptOf(page)).toContainText(ARGUED_FIRST)

    // Named in the address in its place
    await expect(page).toHaveURL(`${OPENED_ADDRESS}&conversation=${FIRST_OF_TWO.id}`)

    // The most recent one again, by its number on the switch between the reviewer's conversations
    await dialog
      .getByRole('button', { name: conversationText('conversationNumber', { number: 2 }) })
      .click()

    // Saying what was argued in it
    await expect(transcriptOf(page)).toContainText(ARGUED)

    // Named in the address again
    await expect(page).toHaveURL(`${OPENED_ADDRESS}&conversation=${RECENT.id}`)

    // Closed
    await dialog.getByRole('button', { name: actionsCopy.close }).click()

    // Which leaves the problem's own address
    await expect(page).toHaveURL(OPENED_ADDRESS)

    // With the problem still on screen under it
    await expect(headingOf(page, OPENED)).toBeVisible()
  })

  test('opens nothing for a link naming a conversation the problem does not list, and lets it go', async ({
    page,
  }) => {
    // Every dialog the page puts up, from the first document on
    const dialogs = await countDialogs(page)

    // A reviewer whose selection holds a pool of problems, one of them argued twice
    await stubSelection(page, 'selection')

    // A link over the problem's conversations to the reviewer's first one, which the backend doesn't keep
    await page.goto(`${OPENED_ADDRESS}&tab=conversations&conversation=${FIRST_OF_TWO.id}`)

    // The problem's conversations, listed
    await expect(conversationRows(page)).toHaveCount(2, { timeout: SETTLE_TIMEOUT_MS })

    // The address, the conversation dropped
    await expect(page).toHaveURL(`${OPENED_ADDRESS}&tab=conversations`)

    // And no dialog, not even for a moment
    expect(dialogs()).toBe(0)
  })

  test('names a conversation opened from its row in the address without a step of its own', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems, one of them argued twice
    await stubSelection(page, 'selection')

    // The pool, every card drawn
    await openPool(page)

    // A problem, opened by its name
    await cardOf(page, OPENED).getByRole('link', { name: OPENED.title }).click()

    // Its conversations, picked
    await page.getByRole('tab', { name: selectionCopy.detail.conversationsTab }).click()

    // Its most recent conversation, opened from its row
    await conversationRows(page).nth(0).click()

    // Named in the address, so a link copied now opens it
    await expect(page).toHaveURL(`${OPENED_ADDRESS}&tab=conversations&conversation=${RECENT.id}`)

    // Back
    await page.goBack()

    // Onto the pool, leaving the problem and its conversation together
    await expect(page).toHaveURL(POOL_ADDRESS)

    // Forward
    await page.goForward()

    // Onto the conversation again
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })
  })

  test('lists every conversation newest first, reads one only once it is opened, and walks them all', async ({
    page,
  }) => {
    // What the backend keeps
    const memory = rememberedSelection(null)

    // The reviewer's first conversation about the problem kept too, so the reviewer holds two
    memory.conversations.push(FIRST_OF_TWO)

    // A reviewer whose selection holds a pool of problems, one of them argued three times
    await stubSelection(page, 'selection', memory)

    // How many conversations have been read in full
    let reads = 0

    // Every read of a conversation, counted as it goes out, the marks opening one makes left out
    page.on('request', (request) => {
      // One more, if it reads a conversation
      if (request.method() === 'GET' && request.url().startsWith(CONVERSATION_ENDPOINT)) reads++
    })

    // The problem argued three times, on its conversations
    await page.goto(`${OPENED_ADDRESS}&tab=conversations`)

    // The conversation rows
    const rows = conversationRows(page)

    // One per conversation
    await expect(rows).toHaveCount(3, { timeout: SETTLE_TIMEOUT_MS })

    // The most recent first, held by the reviewer
    await expect(rows.nth(0)).toContainText(REVIEWER)

    // With how much was said in it
    await expect(rows.nth(0)).toContainText(
      selectionText('conversations.messages', { count: RECENT.transcript.turns.length })
    )

    // The earliest last, held by a reviewer with no username
    await expect(rows.nth(2)).toContainText(messages.profile.defaultUser)

    // With how much was said in it
    await expect(rows.nth(2)).toContainText(
      selectionText('conversations.messages', { count: EARLIER.transcript.turns.length })
    )

    // Time for a read the list set off to go out
    await page.waitForTimeout(LANDING_WINDOW_MS)

    // None did, nothing said in any having been asked for
    expect(reads).toBe(0)

    // The most recent one, opened
    await rows.nth(0).click()

    // The dialog, named by who held it
    const dialog = page.getByRole('dialog', {
      name: conversationText('dialogTitleFor', { author: REVIEWER }),
    })

    // With what was said
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // Under the statement it was argued against
    await expect(dialog).toContainText(`Part 1 of problem ${OPENED.number}.`)

    // Beside the solution it is judged against
    await expect(dialog).toContainText(REFERENCE)

    // Read once, as it opened
    expect(reads).toBe(1)

    // A switch to the reviewer's two conversations about the problem, oldest first, the one open the second
    await expect(
      dialog.getByRole('button', { name: conversationText('conversationNumber', { number: 1 }) })
    ).toHaveAttribute('aria-pressed', 'false')
    await expect(
      dialog.getByRole('button', { name: conversationText('conversationNumber', { number: 2 }) })
    ).toHaveAttribute('aria-pressed', 'true')
    await expect(
      dialog.getByRole('button', { name: conversationText('conversationNumber', { number: 3 }) })
    ).toHaveCount(0)

    // The reviewer's first one, a step along the list
    await dialog.getByRole('button', { name: conversationText('next') }).click()

    // Saying what she argued then
    await expect(transcriptOf(page)).toContainText(ARGUED_FIRST)

    // The earliest, a step further
    await dialog.getByRole('button', { name: conversationText('next') }).click()

    // Named by the reviewer with no username
    await expect(page.getByRole('dialog')).toHaveAccessibleName(
      conversationText('dialogTitleFor', { author: messages.profile.defaultUser })
    )

    // Saying what they argued
    await expect(transcriptOf(page)).toContainText(ARGUED_EARLIER)
  })

  test('marks a conversation argued against a statement since revised', async ({ page }) => {
    // A reviewer whose selection holds a pool of problems, one of them argued before and after a revision
    await stubSelection(page, 'selection')

    // The problem, on its conversations
    await page.goto(`${OPENED_ADDRESS}&tab=conversations`)

    // The conversation rows
    const rows = conversationRows(page)

    // One per conversation
    await expect(rows).toHaveCount(2, { timeout: SETTLE_TIMEOUT_MS })

    // The one argued against the statement the problem has now, unmarked
    await expect(rows.nth(0)).not.toContainText(selectionCopy.conversations.olderStatement)

    // The one argued against the statement as it stood before, marked
    await expect(rows.nth(1)).toContainText(selectionCopy.conversations.olderStatement)
  })

  test('says so when a conversation on the list can no longer be read', async ({ page }) => {
    // What the backend keeps, which the test changes midway
    const memory = rememberedSelection(null)

    // A reviewer whose selection holds a pool of problems, one of them argued twice
    await stubSelection(page, 'selection', memory)

    // The problem, on its conversations
    await page.goto(`${OPENED_ADDRESS}&tab=conversations`)

    // The conversation rows
    const rows = conversationRows(page)

    // One per conversation
    await expect(rows).toHaveCount(2, { timeout: SETTLE_TIMEOUT_MS })

    // The most recent one, dropped by the reviewer who held it after the list was read
    memory.conversations = memory.conversations.filter((conversation) => conversation !== RECENT)

    // Opened from the list still showing it
    await rows.nth(0).click()

    // Said it could not be loaded
    await expect(page.getByRole('dialog')).toContainText(messages.conversationReview.detailFailed, {
      timeout: SETTLE_TIMEOUT_MS,
    })
  })

  test('opens no conversation from the keyboard while the discussion is on screen', async ({
    page,
  }) => {
    // A reviewer whose selection holds a pool of problems, one of them argued twice
    await stubSelection(page, 'selection')

    // The problem, on its discussion
    await page.goto(`${OPENED_ADDRESS}&tab=comments`)

    // Its discussion on screen, the conversations behind it
    await expect(page.getByText(OPENED_COMMENT.content)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // The key that walks the conversations, pressed
    await page.keyboard.press(STEP_KEYS.next)

    // Time for a conversation to open
    await page.waitForTimeout(LANDING_WINDOW_MS)

    // None did
    await expect(page.getByRole('dialog')).toHaveCount(0)
  })

  test('closes a conversation being read once the reviewer who held it has deleted it', async ({
    page,
  }) => {
    // The clock under the test's hand, so the next read comes when the test says
    await page.clock.install()

    // What the backend keeps, which the test changes midway
    const memory = rememberedSelection(null)

    // A reviewer whose selection holds a pool of problems, one of them argued twice
    await stubSelection(page, 'selection', memory)

    // The problem, on its conversations
    await page.goto(`${OPENED_ADDRESS}&tab=conversations`)

    // The most recent conversation, opened
    await conversationRows(page).nth(0).click()

    // Once what was said in it has arrived
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // Dropped by the reviewer who held it
    memory.conversations = memory.conversations.filter((conversation) => conversation !== RECENT)

    // The selection, read again
    await untilSelectionReadAgain(page)

    // The conversation closed, nothing left in it to read
    await expect(page.getByRole('dialog')).toHaveCount(0, { timeout: SETTLE_TIMEOUT_MS })

    // The list holding the one left
    await expect(conversationRows(page)).toHaveCount(1)
  })

  test('offers Mathilda only on a problem with a solution, and lists a conversation held with her', async ({
    page,
  }) => {
    // The backend the chat talks to, which keeps what is said to Mathilda
    const chat = await installHostedBackend(page, 'ready')

    // A reviewer whose selection holds a pool of problems, and lists the conversations held through the chat
    await stubSelection(page, 'selection', rememberedSelection(chat))

    // A problem solved in no language
    await page.goto(OPENED_ADDRESS)

    // Its page
    await expect(headingOf(page, OPENED)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Offering no conversation, Mathilda having no solution to reason from
    await expect(page.getByRole('button', { name: MATHILDA_NAME, exact: true })).toHaveCount(0)

    // A problem solved in English, which the site is read in, on its conversations
    await page.goto(`${SELECTION_PATH}?problem=${BILINGUAL.id}&tab=conversations`)

    // Nobody having talked to her about it yet
    await expect(page.getByRole('tabpanel')).toContainText(selectionCopy.conversations.empty, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // A conversation with her, opened
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Her reply
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, closed
    await page.keyboard.press('Escape')

    // The conversation listed under the problem
    await expect(conversationRows(page)).toHaveCount(1)

    // Her greeting, the argument and her reply in it
    await expect(conversationRows(page)).toContainText(
      selectionText('conversations.messages', { count: 3 })
    )
  })

  test('continues a conversation with Mathilda under the statement it was argued against, saying the problem has been revised since', async ({
    page,
  }) => {
    // The backend the chat talks to, which keeps what is said to Mathilda
    const chat = await installHostedBackend(page, 'ready')

    // A reviewer whose selection holds a pool of problems, read again as the test says
    const answerSelectionWith = await stubSelection(page, 'selection', rememberedSelection(chat))

    // A problem solved in English, which the site is read in
    await page.goto(`${SELECTION_PATH}?problem=${BILINGUAL.id}`)

    // Its page
    await expect(headingOf(page, BILINGUAL)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // The button opening a conversation with Mathilda
    const mathilda = page.getByRole('button', { name: MATHILDA_NAME, exact: true })

    // A conversation with her, opened
    await mathilda.click()

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Her reply
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The problem read again, once the conversation has been saved
    await page.reload()

    // The chat, opened again
    await mathilda.click()

    // On the conversation, continued
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // Saying nothing changed, its statement being the one the problem has
    await expect(page.getByRole('dialog')).not.toContainText(chatCopy.editedSince)

    // The problem's author revising its English statement meanwhile
    answerSelectionWith('revisedInEnglish')

    // The problem read again
    await page.reload()

    // In its revised statement
    await expect(page.getByRole('article').getByText(REVISION)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, opened again
    await mathilda.click()

    // On the conversation, continued
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // Saying the problem has been revised since
    await expect(page.getByRole('dialog')).toContainText(chatCopy.editedSince)

    // Under the statement Mathilda argues, which the revision is not part of
    await expect(page.getByRole('dialog')).not.toContainText(REVISION)

    // A fresh conversation, started beside it
    await page.getByRole('button', { name: chatCopy.newDefense }).click()

    // Under the statement as revised
    await expect(page.getByRole('dialog')).toContainText(REVISION)

    // Unmarked, its statement being the one the problem has now
    await expect(page.getByRole('dialog')).not.toContainText(chatCopy.editedSince)
  })

  test('opens again on the conversation just held, closed before the list of them was read again', async ({
    page,
  }) => {
    // A conversation with Mathilda about a problem nobody has talked to her about yet
    const history = await openMathildaOnBilingual(page)

    // Every read from here on held, so the one her reply sets off is still in flight when the chat closes
    const release = history.hold()

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Her reply
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Still taking arguments while the list of conversations is read again behind it
    await expect(page.locator('textarea')).toBeVisible()

    // The chat, closed straight away
    await closeChat(page)

    // And opened again
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // Taking no argument while it cannot yet tell which conversation it is carrying on
    await expect(page.getByRole('dialog')).toContainText(chatCopy.libraryLoading)
    await expect(page.locator('textarea')).toHaveCount(0)

    // The list of conversations read at last
    release()

    // Carrying on the one just held
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // And taking the next argument
    await expect(page.locator('textarea')).toBeVisible()
  })

  test('opens again on the newer of two conversations, the second closed before the list was read again', async ({
    page,
  }) => {
    // A conversation with Mathilda about a problem nobody has talked to her about yet
    const history = await openMathildaOnBilingual(page)

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Saved, and listed among the problem's conversations once the list has been read again
    await expect(page.getByRole('button', { name: chatCopy.history })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // A second conversation beside it
    await page.getByRole('button', { name: chatCopy.newDefense }).click()

    // Every read from here on held, so the one the second reply sets off is still in flight when the chat closes
    const release = history.hold()

    // What the second one argues
    const secondArgument = 'Pairing the numbers up leaves the second player a reply to every move.'

    // Put to her
    await sendTurn(page, secondArgument)

    // And answered
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, closed straight away
    await closeChat(page)

    // And opened again
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // The list of conversations read at last
    release()

    // Carrying on the second conversation
    await expect(transcriptOf(page)).toContainText(secondArgument, { timeout: SETTLE_TIMEOUT_MS })
  })

  test('opens again on the conversation in hand when the list of them cannot be read again', async ({
    page,
  }) => {
    // A clock the spec can walk forward, so the list read with the conversation can grow old
    await page.clock.install()

    // A conversation with Mathilda about a problem nobody has talked to her about yet
    await openMathildaOnBilingual(page)

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Saved, and listed among the problem's conversations once the list has been read again
    await expect(page.getByRole('button', { name: chatCopy.history })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, closed
    await closeChat(page)

    // Registered after the backend standing in behind it, which is what puts this one first
    await page.route(SESSION_LIST_ADDRESS, async (route) => {
      // An aborted connection is what a student sees when nothing is there to answer them
      await route.abort('connectionrefused')
    })

    // Long enough for the list in hand to count as old, so opening the chat reads it again
    await page.clock.fastForward('01:00')

    // And opened again
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // On the conversation the list in hand holds, the new read never getting through
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })
  })

  test('says so when the list a reopened chat waits on cannot be read, and opens on the conversation once it can', async ({
    page,
  }) => {
    // A conversation with Mathilda about a problem nobody has talked to her about yet
    const history = await openMathildaOnBilingual(page)

    // Every read from here on held, so the one her reply sets off is still in flight when the chat closes
    const release = history.hold()

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Her reply
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, closed straight away
    await closeChat(page)

    // The gate let go, leaving the outage below as what every later read meets
    release()

    // Whether the list can be read, which it cannot until the test says so
    let isListReachable = false

    // Registered after the gate in front of the backend, which is what puts this one first
    await page.route(SESSION_LIST_ADDRESS, async (route) => {
      // Once reachable, on to the backend behind this
      if (isListReachable) {
        await route.fallback()
        return
      }

      // An aborted connection is what a student sees when nothing is there to answer them
      await route.abort('connectionrefused')
    })

    // The chat, opened again
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // Saying so once the read gives up
    await expect(page.getByRole('dialog')).toContainText(chatCopy.conversationUnavailable, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The list reachable again
    isListReachable = true

    // And asked for again
    await page.getByRole('dialog').getByRole('button', { name: actionsCopy.retry }).click()

    // Carrying on the one just held
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })
  })

  test('opens again straight on the conversation just held, once the list of them has been read again', async ({
    page,
  }) => {
    // A conversation with Mathilda about a problem nobody has talked to her about yet
    await openMathildaOnBilingual(page)

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Saved, and listed among the problem's conversations once the list has been read again
    await expect(page.getByRole('button', { name: chatCopy.history })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, closed
    await closeChat(page)

    // And opened again, on the list in hand, which already holds it
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // Carrying on the one just held
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // And taking the next argument
    await expect(page.locator('textarea')).toBeVisible()
  })

  test('waits for the connection before opening on a list known to miss the conversation just held', async ({
    page,
  }) => {
    // A conversation with Mathilda about a problem nobody has talked to her about yet
    const history = await openMathildaOnBilingual(page)

    // Every read from here on held, so the one her reply sets off is still in flight when the chat closes
    const release = history.hold()

    // An argument put to her
    await sendTurn(page, ARGUED)

    // Her reply
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The chat, closed straight away
    await closeChat(page)

    // Every later read let through the gate
    release()

    // The connection lost, which is what holds the next read back now
    await page.context().setOffline(true)

    // The chat, opened again
    await page.getByRole('button', { name: MATHILDA_NAME, exact: true }).click()

    // Taking no argument while it cannot yet tell which conversation it is carrying on
    await expect(page.getByRole('dialog')).toContainText(chatCopy.libraryLoading)
    await expect(page.locator('textarea')).toHaveCount(0)

    // The connection back
    await page.context().setOffline(false)

    // Carrying on the one just held
    await expect(transcriptOf(page)).toContainText(ARGUED, { timeout: SETTLE_TIMEOUT_MS })

    // And taking the next argument
    await expect(page.locator('textarea')).toBeVisible()
  })

  test("writes a comment into a problem's discussion, and counts it on the problem's card", async ({
    page,
  }) => {
    // A reviewer with a username, which the discussion asks for before it takes a comment
    await stubNamedReader(page)

    // Whose selection holds a pool of problems, one of them discussed, its comment already seen
    await stubSelection(page, 'selection', openedCommentSeen())

    // The problem's discussion
    await page.goto(`${OPENED_ADDRESS}&tab=comments`)

    // With what was said in it so far
    await expect(page.getByRole('tabpanel')).toContainText(OPENED_COMMENT.content, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // A comment, sent
    await sendComment(newCommentBox(page), NEW_COMMENT)

    // In the discussion
    await expect(page.getByRole('tabpanel')).toContainText(NEW_COMMENT)

    // Back to the pool by the link on the problem's page
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // The problem's card counting it
    await expect(tabRowOn(cardOf(page, OPENED), 'comments', 2)).toBeVisible()
  })

  test('keeps a comment and a reply left unsent while the reviewer is away from the problem', async ({
    page,
  }) => {
    // A reviewer with a username, which the discussion asks for before it takes a comment
    await stubNamedReader(page)

    // Whose selection holds a pool of problems, one of them discussed, its comment already seen
    await stubSelection(page, 'selection', openedCommentSeen())

    // The problem's discussion
    await page.goto(`${OPENED_ADDRESS}&tab=comments`)

    // With what was said in it so far
    await expect(page.getByRole('tabpanel')).toContainText(OPENED_COMMENT.content, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // A comment, written
    await newCommentBox(page).fill(NEW_COMMENT)

    // A reply, opened under the comment already there
    await page.getByRole('tabpanel').getByRole('button', { name: commentsCopy.reply }).click()

    // And written
    await replyBox(page).fill(REPLY_DRAFT)

    // Back to the pool by the link on the problem's page
    await page.getByRole('link', { name: selectionCopy.detail.backToPool }).click()

    // The problem's discussion again, by the comments row on its card
    await tabRowOn(cardOf(page, OPENED), 'comments', 1).click()

    // The comment as it was left
    await expect(newCommentBox(page)).toHaveValue(NEW_COMMENT)

    // The reply, opened again under the same comment
    await page.getByRole('tabpanel').getByRole('button', { name: commentsCopy.reply }).click()

    // As it was left too
    await expect(replyBox(page)).toHaveValue(REPLY_DRAFT)

    // Cancelled from the keyboard
    await replyBox(page).press('Escape')

    // The page read afresh
    await page.reload()

    // The comment still as it was left
    await expect(newCommentBox(page)).toHaveValue(NEW_COMMENT, { timeout: SETTLE_TIMEOUT_MS })

    // The reply, opened again
    await page.getByRole('tabpanel').getByRole('button', { name: commentsCopy.reply }).click()

    // Empty, since it was cancelled
    await expect(replyBox(page)).toHaveValue('')

    // Closed again, which brings the comment's box back into sight
    await replyBox(page).press('Escape')

    // The comment, sent from the keyboard
    await newCommentBox(page).press('Meta+Enter')

    // Gone from its box
    await expect(newCommentBox(page)).toHaveValue('')

    // The page read afresh once more
    await page.reload()

    // With nothing coming back into the box, since it was sent
    await expect(newCommentBox(page)).toHaveValue('', { timeout: SETTLE_TIMEOUT_MS })
  })

  test('keeps nothing of a reply and a comment sent just as the reviewer left the problem', async ({
    page,
  }) => {
    // A reviewer with a username, which the discussion asks for before it takes a comment
    await stubNamedReader(page)

    // Whose selection holds a pool of problems, one of them discussed
    await stubSelection(page, 'selection')

    // Every call into a discussion, which the test holds while the reviewer leaves
    const discussion = await gateReads(page, `${BACKEND_ORIGIN}/comments*`)

    // The problem's discussion
    await page.goto(`${OPENED_ADDRESS}&tab=comments`)

    // With what was said in it so far
    await expect(page.getByRole('tabpanel')).toContainText(OPENED_COMMENT.content, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // A reply, opened under the comment already there
    await page.getByRole('tabpanel').getByRole('button', { name: commentsCopy.reply }).click()

    // Written
    await replyBox(page).fill(REPLY_DRAFT)

    // And sent on the way out
    await sendThenLeave(page, replyBox(page), discussion)

    // The problem's discussion again
    await page.goto(`${OPENED_ADDRESS}&tab=comments`)

    // A reply opened under the comment already there, which the discussion lists before the one just sent
    await page
      .getByRole('tabpanel')
      .getByRole('button', { name: commentsCopy.reply })
      .first()
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // Empty, since what was written in it went out
    await expect(replyBox(page)).toHaveValue('')

    // Closed, which brings the comment's box back into sight
    await replyBox(page).press('Escape')

    // A comment, written
    await newCommentBox(page).fill(NEW_COMMENT)

    // And sent on the way out
    await sendThenLeave(page, newCommentBox(page), discussion)

    // The problem's discussion again
    await page.goto(`${OPENED_ADDRESS}&tab=comments`)

    // Its box empty, since what was written in it went out
    await expect(newCommentBox(page)).toHaveValue('', { timeout: SETTLE_TIMEOUT_MS })
  })
})
