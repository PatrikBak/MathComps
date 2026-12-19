import { MATHILDA_NAME } from '@/constants/mathilda'

import messages from '../messages/en.json'
import { PROBLEMS_PATH } from './support/backend-routes'
import { sendTurn, transcriptOf } from './support/competitions'
import { installHostedBackend } from './support/hosted-backend'
import { SCRIPTED_REPLIES } from './support/hosted-backend-content'
import { problemCard, searchAnswerWith, stubSearchAnswer } from './support/problem-actions'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The copy the archive reads under, taken from the app's own English messages. */
const problemsCopy = messages.problems

/** The slug of a problem Mathilda takes. */
const ARGUABLE_PROBLEM = 'arguable-problem'

/** The id of the problem Mathilda takes, which a conversation about it is held against. */
const ARGUABLE_PROBLEM_ID = '0193a6e2-5b7c-7d41-9f2a-3c8e1b4d6a71'

/** The statement of the problem Mathilda takes, as the backend argues it. */
const ARGUABLE_STATEMENT =
  'Prove that any arrangement of the letters can be sorted by adjacent swaps.'

/** The slug of a problem Mathilda does not take. */
const PLAIN_PROBLEM = 'plain-problem'

test.describe('Mathilda on the archive cards', () => {
  test('opens her from the card of a problem she takes, on that problem', async ({ page }) => {
    // The backend Mathilda's chat talks to, holding no conversation yet
    const chat = await installHostedBackend(page, 'ready')

    // The problem's statement, which a conversation about it is argued against
    chat.statementsFrom((problemId) =>
      problemId === ARGUABLE_PROBLEM_ID ? { en: ARGUABLE_STATEMENT } : {}
    )

    // One problem Mathilda takes
    await stubSearchAnswer(
      page,
      searchAnswerWith({ [ARGUABLE_PROBLEM]: { id: ARGUABLE_PROBLEM_ID, isArguable: true } })
    )

    // Open the library
    await page.goto(PROBLEMS_PATH)

    // The reader opens Mathilda from the problem's card
    await problemCard(page, ARGUABLE_PROBLEM)
      .getByRole('button', { name: MATHILDA_NAME, exact: true })
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // A first turn, sent
    await sendTurn(page, 'Swapping a pair out of order brings the word closer to sorted')

    // Answered
    await expect(transcriptOf(page)).toContainText(SCRIPTED_REPLIES[0]!, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And held against the problem on the card, named by its id
    expect(chat.sessionsAbout(ARGUABLE_PROBLEM_ID)).toHaveLength(1)
  })

  test('offers no Mathilda on the card of a problem she does not take', async ({ page }) => {
    // One problem Mathilda does not take, with a solution to read
    await stubSearchAnswer(
      page,
      searchAnswerWith({
        [PLAIN_PROBLEM]: { solutionMarkdown: 'Count the swaps each letter needs.' },
      })
    )

    // Open the library
    await page.goto(PROBLEMS_PATH)

    // The problem's card
    const card = problemCard(page, PLAIN_PROBLEM)

    // Drawn once its solution is offered
    await expect(
      card.getByRole('button', { name: problemsCopy.solution, exact: true })
    ).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // With no word for Mathilda beside it
    await expect(card.getByRole('button', { name: MATHILDA_NAME, exact: true })).toHaveCount(0)
  })
})
