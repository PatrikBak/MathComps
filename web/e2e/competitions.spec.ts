import { ROUTES } from '@/i18n/i18n'

import { addressParams } from './support/address'
import { BACKEND_ORIGIN } from './support/backend-routes'
import { areaCopy, areaPath, authCopy, LIST_PATH, roundBlockOf } from './support/competitions'
import {
  installHostedBackend,
  PREPARATION_DESCRIPTION,
  PROBLEM_COUNT,
  problemIdOf,
} from './support/hosted-backend'
import { twoFramesLater } from './support/interaction'
import { signInTestUser } from './support/session'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** A competition that closed a month ago, whose problems the list offers to anybody. */
const CLOSED_COMPETITION_SLUG = 'closed-special-set'

/** A competition still taking entries, whose problems are nobody's to read without one. */
const OPEN_COMPETITION_SLUG = 'open-advanced'

/** The round named for the national round, which says what its contest is. */
const PREPARATION_ROUND_SLUG = 'preparation'

test.describe('the competitions list', () => {
  test('asks a reader with no account for one rather than opening the entry', async ({ page }) => {
    // The competitions surface, on the one state carrying no entry anywhere. The reader has no
    // account of their own: this spec runs without a session
    await installHostedBackend(page, 'first-entry')

    // Open the list
    await page.goto(LIST_PATH)

    // The list says up front what an entry would need of them
    await expect(page.getByText('You can compete once you')).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And no way to be rid of it: there is no account to keep that answer against
    await expect(page.getByRole('button', { name: areaCopy.readiness.dismiss })).toHaveCount(0)

    // Press enter, whose label reads the same in every state
    await page.getByRole('button', { name: areaCopy.enter, exact: true }).first().click()

    // The reader is asked to log in
    await expect(page.getByText(/You must log in to/)).toBeVisible()

    // And no entry dialog opened behind the prompt
    await expect(page.getByRole('dialog')).toHaveCount(0)
  })

  test('signs a reader with no account in with the entry they pressed, the fragment kept', async ({
    page,
  }) => {
    // The competitions surface, on the one state carrying no entry anywhere, read without a session
    await installHostedBackend(page, 'first-entry')

    // Open the list, its address carrying a fragment
    await page.goto(`${LIST_PATH}#kept`)

    // The first way in the list offers
    const enter = page.getByRole('button', { name: areaCopy.enter, exact: true }).first()

    // The way in, drawn once the list has loaded
    await expect(enter).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Press the way in
    await enter.click()

    // Sign in from the prompt
    await page.getByRole('button', { name: authCopy.login }).click()

    // The way back, once the login page carries one
    await expect
      .poll(() => addressParams(page).get('returnUrl'), { timeout: SETTLE_TIMEOUT_MS })
      .not.toBeNull()

    // The login page's way back, resolved on this site
    const returnUrl = new URL(addressParams(page).get('returnUrl') ?? '', page.url())

    // The list again
    expect(returnUrl.pathname).toBe(LIST_PATH)

    // The way back names the competition pressed, so its entry opens there
    expect(returnUrl.searchParams.get('enter')).toMatch(/.+/)

    // The way back keeps the fragment at its end
    expect(returnUrl.hash).toBe('#kept')
  })

  test('asks about the entry a reader pressed once they have signed in, and not again when they step back', async ({
    page,
  }) => {
    // The competitions surface, for a reader with everything an entry needs but a session
    await installHostedBackend(page, 'ready')

    // Open the list
    await page.goto(LIST_PATH)

    // Press enter, once the list has drawn a way in
    await page
      .getByRole('button', { name: areaCopy.enter, exact: true })
      .first()
      .click({ timeout: SETTLE_TIMEOUT_MS })

    // On to the sign-in page from the prompt
    await page.getByRole('button', { name: authCopy.login }).click()
    await expect(page).toHaveURL(new RegExp(ROUTES.LOGIN), { timeout: SETTLE_TIMEOUT_MS })

    // Sign in there
    await signInTestUser(page)

    // The entry's own question, back on the list
    const confirm = page.getByRole('button', { name: areaCopy.dialog.confirm })
    await expect(confirm).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Closed unanswered
    await page.keyboard.press('Escape')
    await expect(confirm).toHaveCount(0)

    // A step back, onto the sign-in page, which sends a signed-in reader on to the list once more
    await page.goBack()
    await expect(page).toHaveURL(LIST_PATH, { timeout: SETTLE_TIMEOUT_MS })
    await twoFramesLater(page)

    // Where nothing is asked
    await expect(page.getByRole('dialog')).toHaveCount(0)
  })

  test('opens a closed competition it offers them to a reader with no account', async ({
    page,
  }) => {
    // The competitions surface, read without a session
    await installHostedBackend(page, 'first-entry')

    // The area of a competition that closed a month ago, which the list links them to
    await page.goto(areaPath(CLOSED_COMPETITION_SLUG))

    // The whole set is drawn: it went public when the competition ended
    await expect(page.getByRole('article')).toHaveCount(PROBLEM_COUNT, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And the area is where they stay, rather than being sent back to the list
    await expect(page).toHaveURL(new RegExp(`/mathilding/${CLOSED_COMPETITION_SLUG}$`))

    // With how each of them was meant to go, nobody being in the middle of solving one
    await expect(
      page.getByRole('button', { name: areaCopy.officialSolution, exact: true })
    ).toHaveCount(PROBLEM_COUNT)

    // No invitation to argue one of them, arguing a problem being done as somebody
    await expect(page.getByRole('button', { name: areaCopy.startDefense })).toHaveCount(0)

    // And nothing at all to type into, a note about a solution being somebody's too
    await expect(page.locator('textarea')).toHaveCount(0)
  })

  test('sends a reader with no account back from a competition still taking entries', async ({
    page,
  }) => {
    // The competitions surface, read without a session
    await installHostedBackend(page, 'first-entry')

    // The area of a competition whose window is open, which is read through an entry and nothing else
    await page.goto(areaPath(OPEN_COMPETITION_SLUG))

    // Back on the list, an entry being what opens it and an account being what holds one
    await expect(page).toHaveURL(/\/mathilding$/, { timeout: SETTLE_TIMEOUT_MS })

    // Asked for that account, rather than told the competition is not theirs, which explains nothing
    await expect(page.getByText(areaCopy.areaAuthReason)).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And handed the way to get one
    await expect(page.getByRole('button', { name: authCopy.login })).toBeVisible()
  })

  test('asks a reader with no account to sign in for the thread a link names, and back to it', async ({
    page,
  }) => {
    // The competitions surface, read without a session
    await installHostedBackend(page, 'first-entry')

    // A link into the thread about the first problem of the competition that closed a month ago
    const link = `${areaPath(CLOSED_COMPETITION_SLUG)}?feedback=${problemIdOf(CLOSED_COMPETITION_SLUG, 1)}`
    await page.goto(link)

    // The set, drawn as it is for anybody
    await expect(page.getByRole('article')).toHaveCount(PROBLEM_COUNT, {
      timeout: SETTLE_TIMEOUT_MS,
    })

    // Asked to sign in for the thread, which only an account has
    await expect(page.getByText(areaCopy.feedbackAuthReason)).toBeVisible()

    // Signing in from there
    await page.getByRole('button', { name: authCopy.login }).click()

    // Which comes back to the link, thread and all
    await expect
      .poll(() => addressParams(page).get('returnUrl'), { timeout: SETTLE_TIMEOUT_MS })
      .toBe(link)
  })

  test('says what a round named in its own right is, under its terms', async ({ page }) => {
    // The competitions surface, read without a session
    await installHostedBackend(page, 'first-entry')

    // The round named for the national round, by the address naming it
    await page.goto(`${LIST_PATH}?round=${PREPARATION_ROUND_SLUG}`)

    // The round's block
    const block = roundBlockOf(page, PREPARATION_ROUND_SLUG)

    // The round's card says what its contest is
    await expect(block.getByText(PREPARATION_DESCRIPTION.en, { exact: true })).toBeVisible({
      timeout: SETTLE_TIMEOUT_MS,
    })

    // And draws no row for its one competition, which has nothing to press while the round is still to come
    await expect(block.locator('[data-competition-slug]')).toBeHidden()
  })

  test('says the list failed to load rather than that nothing is scheduled', async ({ page }) => {
    // The competitions surface
    await installHostedBackend(page, 'first-entry')

    // Whose one read then stops answering
    await page.route(`${BACKEND_ORIGIN}/competitions`, (route) => route.abort('connectionrefused'))

    // Open the list
    await page.goto(LIST_PATH)

    // Which says the read failed
    await expect(page.getByText(areaCopy.loadFailed)).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // And not that the program has nothing on, which a failed read is in no position to say
    await expect(page.getByText(areaCopy.noCompetitions)).toHaveCount(0)
  })
})
