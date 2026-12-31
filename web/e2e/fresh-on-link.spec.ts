import type { Page } from '@playwright/test'

import { HARNESS_COPY, HARNESS_ROUTE } from '@/app/[locale]/dev/fresh-on-link/fresh-on-link-harness'
import { RETURN_URL_PARAM } from '@/constants/auth-constants'
import { ROUTES } from '@/i18n/i18n'

import { comeBackByLink, ELSEWHERE_PATH, followLink } from './support/address'
import { signInTestUser } from './support/session'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The dev page holding a counter that starts over with a link, in English. */
const HARNESS_PATH = `/en${HARNESS_ROUTE}`

/** A link to the page naming something in its query. */
const NAMING_LINK = `${HARNESS_PATH}?probe=1`

/** The sign-in page, which sends a reader who signs in there back to {@link NAMING_LINK}, a fragment at its end. */
const SIGN_IN_ADDRESS = `/en${ROUTES.LOGIN}?${new URLSearchParams({ [RETURN_URL_PARAM]: `${NAMING_LINK}#kept` })}`

/**
 * Waits until the page says how many presses there have been.
 *
 * @param page - The page.
 * @param count - How many it should say.
 */
async function expectPresses(page: Page, count: number): Promise<void> {
  // The counter's own line, on whichever visit is on screen
  await expect(page.getByRole('status').filter({ visible: true })).toHaveText(
    HARNESS_COPY.presses(count),
    { timeout: SETTLE_TIMEOUT_MS }
  )
}

/**
 * Presses the counter's button once, on a counter that has just started.
 *
 * @param page - The page.
 */
async function pressOnce(page: Page): Promise<void> {
  // Nothing pressed yet
  await expectPresses(page, 0)

  // Pressed
  await page.getByRole('button', { name: HARNESS_COPY.press }).click()

  // And counted
  await expectPresses(page, 1)
}

test.describe('a page that a link starts over', () => {
  test('starts over with every link naming something, one followed before included', async ({
    page,
  }) => {
    // The page, opened on a link naming something
    await page.goto(NAMING_LINK)

    // The reader leaves something behind on it, and the same link brings them back from elsewhere
    await pressOnce(page)
    await comeBackByLink(page, NAMING_LINK)

    // To a page that has started over, where they leave something behind again
    await pressOnce(page)
    await comeBackByLink(page, NAMING_LINK)

    // And which starts over the next time too
    await expectPresses(page, 0)
  })

  test('comes back as it was left with a bare link, and with a step back', async ({ page }) => {
    // The page
    await page.goto(HARNESS_PATH)

    // The reader leaves something behind on it
    await pressOnce(page)

    // A bare link brings them back from elsewhere
    await comeBackByLink(page, HARNESS_PATH)

    // To what they left
    await expectPresses(page, 1)

    // They go elsewhere again, and step back
    await followLink(page, ELSEWHERE_PATH)
    await page.goBack()

    // To what they left once more
    await expectPresses(page, 1)
  })

  test('comes back as it was left from signing in, and starts over with a link after that', async ({
    page,
  }) => {
    // The page, opened on a link naming something
    await page.goto(NAMING_LINK)

    // The reader leaves something behind on it
    await pressOnce(page)

    // They sign in, and are sent back
    await followLink(page, SIGN_IN_ADDRESS)
    await signInTestUser(page)

    // To what they left
    await expectPresses(page, 1)

    // The same address again, by a link this time
    await comeBackByLink(page, NAMING_LINK)

    // To a page that has started over
    await expectPresses(page, 0)
  })
})
