import type { Page } from '@playwright/test'

import { ROUND_ATTRIBUTE } from '@/components/features/hosted-competitions/constants/round-list-attributes'

import { areaCopy, LIST_PATH } from './support/competitions'
import { installHostedBackend } from './support/hosted-backend'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The finished round of the fake the server says is still being marked. */
const ROUND_BEING_MARKED = 'past-21'

/** Another finished round of the fake, which the server says is marked. */
const ROUND_MARKED = 'past-52'

/** How many students the server says talked a problem through. */
const STUDENTS = 16

/** How many problems the server says were talked through. */
const SOLUTIONS = 108

/**
 * Opens the list and waits until the server has answered what the finished rounds left behind.
 *
 * @param page - The page.
 */
async function openList(page: Page): Promise<void> {
  // The list, and the read of what the finished rounds left behind that it makes
  await Promise.all([
    page.waitForResponse((response) => new URL(response.url()).pathname === '/competitions/stats'),
    page.goto(LIST_PATH),
  ])

  // Once the list has drawn its rounds
  await expect(page.locator(ROUND_ATTRIBUTE.anySelector).first()).toBeVisible({
    timeout: SETTLE_TIMEOUT_MS,
  })
}

test.describe('what the finished rounds left behind', () => {
  test('is said under the finished rounds, and the round still being marked says so', async ({
    page,
  }) => {
    // A server that counted the finished groups and is still marking one of them
    await installHostedBackend(page, 'first-entry', {
      stats: {
        students: STUDENTS,
        solutions: SOLUTIONS,
        groupsBeingMarked: [ROUND_BEING_MARKED],
      },
    })

    // The list, once the server has answered
    await openList(page)

    // The sentence naming what the server counted
    await expect(
      page
        .locator('p')
        .filter({ hasText: String(STUDENTS) })
        .filter({ hasText: String(SOLUTIONS) })
    ).toBeVisible()

    // A function which finds one round's block in the list
    const blockOf = (roundSlug: string) => page.locator(ROUND_ATTRIBUTE.selectorFor(roundSlug))

    // The round still being marked says so
    await expect(blockOf(ROUND_BEING_MARKED)).toContainText(areaCopy.resultsPending)

    // A round that is marked does not
    await expect(blockOf(ROUND_MARKED)).not.toContainText(areaCopy.resultsPending)
  })

  test('is left unsaid while the server does not have the read, and the list still draws', async ({
    page,
  }) => {
    // A server with no stats route
    await installHostedBackend(page, 'first-entry')

    // The list, though the server answers the read as not found
    await openList(page)

    // No sentence under the finished rounds
    await expect(page.locator('p').filter({ hasText: String(SOLUTIONS) })).toHaveCount(0)

    // No round says it is being marked
    await expect(page.getByText(areaCopy.resultsPending)).toHaveCount(0)
  })
})
