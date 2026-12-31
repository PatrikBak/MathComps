import type { Page } from '@playwright/test'
import type { useRouter } from 'next/navigation'

import { expect, SETTLE_TIMEOUT_MS } from './test'

/** What Next puts on a page's window. */
type NextGlobals = {
  /** The router the site's links go through. */
  router: ReturnType<typeof useRouter>
}

/** A page's window, with what Next puts on it. */
type WindowWithNext = typeof window & {
  /** What Next puts on it. */
  next: NextGlobals
}

/** A page of the site for a reader to go to between two visits of another one. */
export const ELSEWHERE_PATH = '/en/about'

/**
 * The address's query parameters, as Playwright's own copy of the address holds them.
 *
 * @param page - The page whose URL to read.
 *
 * @returns The URL's query parameters.
 */
export function addressParams(page: Page): URLSearchParams {
  // The query half of wherever the reader currently is
  return new URL(page.url()).searchParams
}

/**
 * One query parameter of the address this instant, read off the page itself, since a step the page pushes onto
 * history reaches Playwright's own copy of the address only later.
 *
 * @param page - The page.
 * @param param - The parameter.
 *
 * @returns Its value, or null while the address has none.
 */
export function locationParam(page: Page, param: string): Promise<string | null> {
  // Read off the page's own address
  return page.evaluate((name) => new URLSearchParams(window.location.search).get(name), param)
}

/**
 * Where the address stands in Playwright's own copy of it, its path and query without the origin.
 *
 * @param page - The page.
 *
 * @returns The path and the query, the query with its question mark.
 */
export function addressOf(page: Page): string {
  // The address as Playwright's own copy holds it
  const address = new URL(page.url())

  // Everything past the origin
  return `${address.pathname}${address.search}`
}

/**
 * Follows a link from the page on screen to another of the site's pages, going there without a page load the way the
 * site's own links do. The address goes straight to the router those links go through, so the page on screen needs no
 * such link.
 *
 * @param page - The page.
 * @param address - The link's address, its path and query.
 */
export async function followLink(page: Page, address: string): Promise<void> {
  // The link, followed
  await page.evaluate((target) => (window as WindowWithNext).next.router.push(target), address)

  // The path it leads to
  const [path] = address.split('?')

  // Once the reader is there. The query is the page's own to change from then on
  await expect
    .poll(() => page.evaluate(() => window.location.pathname), { timeout: SETTLE_TIMEOUT_MS })
    .toBe(path)
}

/**
 * Takes the reader to {@link ELSEWHERE_PATH} and has a link bring them back, to the page as Next kept it. The page has
 * to have answered the reader before that, since one left before it runs in the browser is not kept.
 *
 * @param page - The page.
 * @param address - The address of the link that brings them back, its path and query.
 */
export async function comeBackByLink(page: Page, address: string): Promise<void> {
  // Off the page
  await followLink(page, ELSEWHERE_PATH)

  // And back to it
  await followLink(page, address)
}

/**
 * Takes two steps back through history from where {@link comeBackByLink} brought the reader, through
 * {@link ELSEWHERE_PATH} and onto the visit they left for it.
 *
 * @param page - The page.
 */
export async function stepBackToVisitBefore(page: Page): Promise<void> {
  // Off the page
  await page.goBack()
  await expect(page).toHaveURL(ELSEWHERE_PATH)

  // And onto the visit before
  await page.goBack()
}
