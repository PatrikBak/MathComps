import type { Locator, Page } from '@playwright/test'

import { ROUND_ATTRIBUTE } from '@/components/features/hosted-competitions/constants/round-list-attributes'

import { roundBlockOf } from './competitions'

/** The rounds of the fake that take entries now, which the list starts open. */
export const ROUNDS_TAKING_ENTRIES = ['open', 'open-special']

/**
 * Finds the button that opens and folds one round.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 *
 * @returns The round's row.
 */
export function rowOf(page: Page, roundSlug: string): Locator {
  // The one button in the round's block that says whether the round is open
  return roundBlockOf(page, roundSlug).locator('button[aria-expanded]').first()
}

/**
 * Finds every round's block in a part of the page.
 *
 * @param within - The page, or the one part of it to look in.
 *
 * @returns The blocks, in the order they are drawn.
 */
export function blocksIn(within: Page | Locator): Locator {
  // Every element carrying a round's slug
  return within.locator(ROUND_ATTRIBUTE.anySelector)
}

/**
 * Reads the slugs of the rounds whose blocks a locator matches.
 *
 * @param blocks - The blocks.
 *
 * @returns Their slugs, in the order the blocks are drawn.
 */
export async function slugsOf(blocks: Locator): Promise<string[]> {
  // Each block, read for the slug it carries
  return await blocks.evaluateAll(
    (elements, name) => elements.map((element) => element.getAttribute(name) ?? ''),
    ROUND_ATTRIBUTE.name
  )
}

/**
 * Reads the slugs of the rounds that are open.
 *
 * @param page - The page the list is open on.
 *
 * @returns Their slugs, in the order the blocks are drawn.
 */
export function openRoundsIn(page: Page): Promise<string[]> {
  // The blocks whose row says its round is open
  return slugsOf(blocksIn(page).filter({ has: page.locator('button[aria-expanded="true"]') }))
}

/**
 * Keeps only the rounds that are drawn, so an expectation written for the whole fake still holds on a date
 * which puts some of its rounds in another school year.
 *
 * @param expected - The rounds in the order they are expected.
 * @param drawn - The rounds actually drawn.
 *
 * @returns The expected rounds that are drawn, in the expected order.
 */
export function onlyDrawn(expected: string[], drawn: string[]): string[] {
  // The expected order, without the rounds the list does not show
  return expected.filter((slug) => drawn.includes(slug))
}
