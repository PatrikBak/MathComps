import { gateReads } from './support/answer-gate'
import { BACKEND_ORIGIN } from './support/backend-routes'
import {
  actionsCopy,
  areaCopy,
  areaPath,
  chatCopy,
  LIST_PATH,
  sendTurn,
  transcriptOf,
} from './support/competitions'
import {
  COMPETITION_SLUG,
  installHostedBackend,
  isHintClickSent,
  nextTurnSent,
  PROBLEM_COUNT,
} from './support/hosted-backend'
import {
  ENDING_MESSAGE,
  HINT_LINE,
  OPENER,
  SCRIPTED_REPLIES,
} from './support/hosted-backend-content'
import { twoFramesLater } from './support/interaction'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

test.describe('asking Mathilda for a hint', () => {
  test('sends the press with nothing written, and marks it in the transcript', async ({ page }) => {
    // A student forty minutes into a graded two-hour clock
    await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in, nothing written in it yet
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // The press is watched for as it goes out
    const sent = nextTurnSent(page)

    // Press the hint, there before a word is written and saying it costs points here
    await page.getByRole('button', { name: chatCopy.hint.labelCostsPoints }).click()

    // The request names the press
    expect(isHintClickSent(await sent)).toBe(true)

    // The transcript
    const transcript = transcriptOf(page)

    // Showing the line the backend wrote for the press
    await expect(transcript.getByText(HINT_LINE)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Marked as a press rather than as typed words
    await expect(transcript.getByText(chatCopy.hint.mark)).toBeVisible()

    // And Mathilda answers it
    await expect(transcript.getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
  })

  test('asks how it is going only once the student has typed a turn', async ({ page }) => {
    // A student inside a competition
    await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // A hint pressed before anything is typed
    await page.getByRole('button', { name: chatCopy.hint.labelCostsPoints }).click()

    // The transcript
    const transcript = transcriptOf(page)

    // Mathilda's answer to the press
    await expect(transcript.getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The question of how it is going
    const question = page.getByRole('button', { name: chatCopy.feedbackTitle })

    // The question isn't asked: the student has argued nothing yet
    await expect(question).toHaveCount(0)

    // A turn the student types
    await sendTurn(page, 'Suppose the bound fails.')

    // Mathilda's answer to the typed turn
    await expect(transcript.getByText(SCRIPTED_REPLIES[1]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Now the question is asked
    await expect(question).toBeVisible()
  })

  test('asks for a hint mid-conversation, leaving what is half written where it is', async ({
    page,
  }) => {
    // A student inside a competition
    await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // A first turn
    await sendTurn(page, 'Suppose the bound fails.')

    // The transcript
    const transcript = transcriptOf(page)

    // Mathilda's answer to the first turn
    await expect(transcript.getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Half an argument
    const halfWritten = 'Then the second case'

    // Written into the composer, not sent
    await page.locator('textarea').fill(halfWritten)

    // The press is watched for as it goes out
    const sent = nextTurnSent(page)

    // A hint asked for on top of the half-written argument
    await page.getByRole('button', { name: chatCopy.hint.labelCostsPoints }).click()

    // The request names the press
    expect(isHintClickSent(await sent)).toBe(true)

    // Mathilda answers it, so the backend took the press with nothing of the draft in it
    await expect(transcript.getByText(SCRIPTED_REPLIES[1]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The stored turn, which replaced the one on the screen, still marked as a press
    await expect(transcript.getByText(chatCopy.hint.mark)).toBeVisible()

    // The half-written argument is still in the composer, to be finished
    await expect(page.locator('textarea')).toHaveValue(halfWritten)
  })

  test('takes a hint back without putting words in the composer', async ({ page }) => {
    // A student with an entry still to spend
    await installHostedBackend(page, 'ready')

    // Open the list, where the practice run is taken
    await page.goto(LIST_PATH)

    // Press try: a practice run grades nobody, so its conversations can be rewound
    await page.getByRole('button', { name: areaCopy.try }).first().click()

    // And confirm the dialog
    await page.getByRole('button', { name: areaCopy.dialog.confirm }).click()

    // Inside, on a set nobody has argued yet
    await expect(page.getByRole('article')).toHaveCount(PROBLEM_COUNT, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // Ask for a hint
    await page.getByRole('button', { name: chatCopy.hint.label, exact: true }).click()

    // The transcript
    const transcript = transcriptOf(page)

    // And Mathilda answers it
    await expect(transcript.getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Rewind to the press, the turn after Mathilda's greeting
    await page.getByRole('button', { name: chatCopy.rewind }).nth(1).click()

    // And confirm the dialog
    await page.getByRole('button', { name: actionsCopy.confirm }).click()

    // The press gone from the transcript
    await expect(transcript.getByText(HINT_LINE)).toHaveCount(0, { timeout: SETTLE_TIMEOUT_MS })

    // Once the page has caught up with the rewind
    await twoFramesLater(page)

    // Nothing in the composer: the student wrote nothing
    expect(await page.locator('textarea').inputValue()).toBe('')
  })

  test('stands right under her latest turn, and steps aside while she answers', async ({
    page,
  }) => {
    // A student inside a competition
    await installHostedBackend(page, 'running')

    // Every new conversation's answer held at a gate the test opens
    const answers = await gateReads(page, `${BACKEND_ORIGIN}/defense/sessions`)

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // The hint
    const hint = page.getByRole('button', { name: chatCopy.hint.labelCostsPoints })

    // Mathilda's greeting
    const greeting = transcriptOf(page).getByText(OPENER)

    // The hint shows
    await expect(hint).toBeVisible()

    // Where the hint sits
    const hintBox = (await hint.boundingBox())!

    // Where the greeting sits
    const greetingBox = (await greeting.boundingBox())!

    // The gap from the greeting's bottom edge to the hint
    const gapUnderGreeting = hintBox.y - (greetingBox.y + greetingBox.height)

    // Below the greeting
    expect(gapUnderGreeting).toBeGreaterThan(0)

    // Right under it rather than anywhere further down
    expect(gapUnderGreeting).toBeLessThan(64)

    // Above the composer
    expect(hintBox.y).toBeLessThan((await page.locator('textarea').boundingBox())!.y)

    // Mathilda's next answer held back
    const release = answers.hold()

    // A turn sent
    await sendTurn(page, 'Suppose the bound fails.')

    // The hint is gone while Mathilda answers
    await expect(hint).toHaveCount(0)

    // Her answer let through
    release()

    // And shown in the transcript
    await expect(transcriptOf(page).getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And the hint back under it
    await expect(hint).toBeVisible()
  })

  test('goes once she has no more questions, and comes back when she asks again', async ({
    page,
  }) => {
    // A student inside a competition
    await installHostedBackend(page, 'running')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // The hint
    const hint = page.getByRole('button', { name: chatCopy.hint.labelCostsPoints })

    // There before a word is written
    await expect(hint).toBeVisible()

    // The whole solution put to Mathilda
    await sendTurn(page, ENDING_MESSAGE)

    // Which she answers with no more questions
    await expect(transcriptOf(page).getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Nothing left to ask a hint for, at any price
    await expect(
      page.getByRole('dialog').getByRole('button', { name: chatCopy.hint.label })
    ).toHaveCount(0)

    // The student writes again
    await sendTurn(page, 'One more thing about the second case.')

    // And Mathilda asks something
    await expect(transcriptOf(page).getByText(SCRIPTED_REPLIES[1]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // So the hint is back
    await expect(hint).toBeVisible()
  })

  test('stops saying a hint costs points once the clock runs out mid-conversation', async ({
    page,
  }) => {
    // A clock the spec can walk forward
    await page.clock.install()

    // An entry with ninety seconds left on it
    await installHostedBackend(page, 'expiring')

    // Open its area
    await page.goto(areaPath(COMPETITION_SLUG))

    // Start a conversation about the first problem
    await page.getByRole('button', { name: areaCopy.startDefense }).first().click()

    // And a composer to write in
    await expect(page.locator('textarea')).toBeEditable({ timeout: SETTLE_TIMEOUT_MS })

    // A first turn while the run still counts
    await sendTurn(page, 'Suppose the bound fails.')

    // Mathilda's answer to the first turn
    await expect(transcriptOf(page).getByText(SCRIPTED_REPLIES[0]!)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // The run still counts, so the hint says what it costs
    await expect(page.getByRole('button', { name: chatCopy.hint.labelCostsPoints })).toBeVisible()

    // Past the ninety seconds
    await page.clock.fastForward('02:00')

    // The page asked again, and the answer is that nothing counts now
    await expect(page.getByRole('button', { name: chatCopy.hint.label, exact: true })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })
  })
})
