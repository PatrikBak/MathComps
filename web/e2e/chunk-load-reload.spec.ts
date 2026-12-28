import type { Page } from '@playwright/test'

import { ROUTES } from '@/i18n/i18n'

import { fillSessionStorage } from './support/emulation'
import { expect, test } from './support/test'
import { countPageLoads, recordHeadings } from './support/watchers'

/**
 * The handouts page in English, whose outro opens the contact form, a modal loaded on demand. The locale is
 * fixed here because it picks the copy the assertions match on.
 */
const HANDOUTS_PATH = `/en${ROUTES.HANDOUTS}`

/** The copy the page reads in. */
const copy = {
  /** The link in the handouts outro that opens the contact form. */
  open: 'send feedback',
  /** A field of the contact form, there once its chunk has loaded. */
  formField: 'Name',
  /** The heading of the page shown when rendering fails. */
  errorTitle: 'Something went wrong',
} as const

/**
 * Takes the loaded page's deployment away, as happens to a page kept open past skew protection. From then on
 * each script of the app the page asks for answers 410, while a document it loads later gets its scripts.
 * All of them are refused, since which files a click asks for can differ from one load to the next.
 *
 * @param page - The page, already loaded.
 */
async function expireDeployment(page: Page): Promise<void> {
  // Whether the page still shows the document whose deployment is gone
  let isExpired = true

  // The page's requests, watched for its next document
  page.on('request', (request) => {
    // A new document for the page itself, asked for ahead of any of that document's scripts
    if (request.isNavigationRequest() && request.frame() === page.mainFrame()) isExpired = false
  })

  // The app's scripts, refused while the old document shows
  await page.route(
    (url) => url.pathname.startsWith('/_next/static/') && url.pathname.endsWith('.js'),
    async (route) => {
      // Gone, as an expired deployment answers
      if (isExpired) return route.fulfill({ status: 410 })

      // From the server for the next document
      return route.fallback()
    }
  )
}

test.describe('a chunk that fails to load', () => {
  test('reloads the page once, and the next click opens the form', async ({ page }) => {
    // Every heading the page shows
    const headings = await recordHeadings(page)

    // Every document the page loads
    const pageLoads = countPageLoads(page)

    // The handouts page
    await page.goto(HANDOUTS_PATH)

    // The page's deployment gone, as after a deploy under a page kept open
    await expireDeployment(page)

    // The reload, awaited from before the click that causes it
    const reloaded = page.waitForEvent('load')

    // The form asked for, whose chunk fails
    await page.getByRole('button', { name: copy.open }).click()

    // The page reloaded itself
    await reloaded

    // The form asked for again, on the fresh page
    await page.getByRole('button', { name: copy.open }).click()

    // The form, there
    await expect(page.getByLabel(copy.formField)).toBeVisible()

    // Loaded twice
    expect(pageLoads()).toBe(2)

    // And the error page never showed, not even for a moment
    expect(headings()).not.toContain(copy.errorTitle)
  })

  test('shows the error page once it still fails after the reload', async ({ page }) => {
    // Every document the page loads
    const pageLoads = countPageLoads(page)

    // The handouts page
    await page.goto(HANDOUTS_PATH)

    // The page's deployment gone
    await expireDeployment(page)

    // The reload, awaited from before the click that causes it
    const reloaded = page.waitForEvent('load')

    // The form asked for, whose chunk fails
    await page.getByRole('button', { name: copy.open }).click()

    // The page reloaded itself
    await reloaded

    // The fresh page's deployment gone too
    await expireDeployment(page)

    // The form asked for again, whose chunk fails again
    await page.getByRole('button', { name: copy.open }).click()

    // The error page
    await expect(page.getByRole('heading', { name: copy.errorTitle })).toBeVisible()

    // After a single reload
    expect(pageLoads()).toBe(2)
  })

  test('shows the error page without reloading in a tab that cannot record the reload', async ({
    page,
  }) => {
    // A tab whose session storage is full
    await fillSessionStorage(page)

    // Every document the page loads
    const pageLoads = countPageLoads(page)

    // The handouts page
    await page.goto(HANDOUTS_PATH)

    // The page's deployment gone
    await expireDeployment(page)

    // The form asked for, whose chunk fails
    await page.getByRole('button', { name: copy.open }).click()

    // The error page, since a reload nothing records could repeat forever
    await expect(page.getByRole('heading', { name: copy.errorTitle })).toBeVisible()

    // Without a reload
    expect(pageLoads()).toBe(1)
  })
})
