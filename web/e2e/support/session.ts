import { clerk } from '@clerk/testing/playwright'
import type { Page } from '@playwright/test'

import messages from '../../messages/en.json'

/**
 * Reads a value the environment must hold for a sign-in to proceed.
 *
 * @param name - The environment variable's name.
 *
 * @returns The variable's value.
 */
function requireEnv(name: string): string {
  // Whatever the local environment holds under that name
  const value = process.env[name]

  // Left absent or blank, the value reaches Clerk as it is, and whatever goes wrong shows up there, far
  // from the variable behind it. A bare `KEY=` line is the likelier of the two, so an empty value counts
  // as missing rather than being handed over.
  if (value === undefined || value.trim() === '') {
    throw new Error(`Missing ${name}. Add it to web/.env.local.`)
  }

  // Hand back the value
  return value
}

/** How long Clerk gets to boot, held under a test's own timeout so this wait is the one that fires. */
const CLERK_BOOT_TIMEOUT_MS = 15_000

/**
 * Waits for Clerk's client to finish booting, and names Clerk when it never does.
 *
 * Every helper here reaches through window.Clerk, and each simply waits while the client is still
 * booting. A client that never finishes therefore surfaces as a bare test timeout on whichever line
 * touched it first, and every test behind it reports a failure of its own, none of them naming Clerk.
 *
 * @param page - The page whose Clerk client to wait on.
 */
export async function waitForClerk(page: Page): Promise<void> {
  // Wait for the client to say it is up
  try {
    await page.waitForFunction(() => window.Clerk?.loaded === true, null, {
      timeout: CLERK_BOOT_TIMEOUT_MS,
    })
  } catch {
    // Name the likely cause, which a bare timeout never does
    throw new Error(
      `Clerk did not finish loading within ${CLERK_BOOT_TIMEOUT_MS}ms. The app and the Clerk instance ` +
        'are usually looping over the handshake redirect, which they do while the dev-browser cookie ' +
        'never lands. Clerk leaves the Secure attribute off that cookie for a browser calling itself ' +
        'HeadlessChrome, and Chromium refuses a SameSite=None cookie without it, so check that ' +
        'playwright.config.ts still hands the run a User-Agent.'
    )
  }
}

/**
 * Signs the test account in, once Clerk's client on the page is up to sign it in with.
 *
 * The account is signed in through Clerk's own API rather than the form, since Turnstile deadlocks
 * an automated browser. It goes in on a one-time ticket Clerk's backend API mints with the secret key,
 * so no password passes through the page, where the trace of a failed test would record it and CI would
 * publish it. The session this mints belongs to the page it was minted on, which is what lets a test
 * end it without taking any other test's session down with it.
 *
 * @param page - The page to sign in on, sitting on a page of the app so that Clerk boots.
 */
export async function signInTestUser(page: Page): Promise<void> {
  // Nothing can be signed in until the client is up
  await waitForClerk(page)

  // The account the suite runs as
  await clerk.signIn({ page, emailAddress: requireEnv('E2E_CLERK_USER_EMAIL') })
}

/**
 * Ends the session the page is holding, without leaving the page it is on.
 *
 * Clerk's own sign-out navigates, and a test whose page has moved on proves nothing about what the
 * page it left behind would have done. Removing the session instead leaves the reader exactly where
 * they were, which is the whole of what these tests are about.
 *
 * @param page - The page whose session to end.
 */
export async function endSessionInPlace(page: Page): Promise<void> {
  // Clerk revokes the session and tells the app about it, all without touching the URL
  await page.evaluate(async () => {
    await window.Clerk.session?.remove()
  })
}

/**
 * Takes the session away from Clerk's client while leaving React believing the reader is still signed
 * in, which is the state a token mint fails in.
 *
 * Clerk reads `clerk.session` live every time it mints a token, while the app's `isSignedIn` is the
 * snapshot React last heard about through Clerk's listeners. {@link endSessionInPlace} moves both,
 * so the app takes its not-signed-in path and the mint is never attempted. Redefining the property
 * tells nobody, so the snapshot stays put and the mint runs and comes back empty-handed.
 *
 * @param page - The page whose session to take away.
 */
export async function dropSessionWithoutNotifying(page: Page): Promise<void> {
  // Clerk's own client is the object the token mint reaches through, so the session goes missing there
  await page.evaluate(() => {
    Object.defineProperty(window.Clerk, 'session', { configurable: true, get: () => null })
  })
}

/**
 * The offer to sign in a visitor gets when they try something that needs an account.
 *
 * @param reason - What the account is needed for, as the thing they tried puts it.
 *
 * @returns The sentence the offer reads.
 */
export function loginPromptFor(reason: string): string {
  // The reason is the only thing that varies between one offer and the next
  return messages.auth.loginRequired.replace('{reason}', reason)
}
