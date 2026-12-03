import { PROBLEM_CARD_ATTRIBUTE } from '@/components/features/problems/constants/problem-list-attributes'

import messages from '../messages/en.json'
import { NARROW_BAR_WINDOW, openArchive, WIDE_BAR_WINDOW } from './support/archive-filters'
import { loginPromptFor, waitForClerk } from './support/session'
import { expect, test } from './support/test'

/** The copy the archive's cards read under, taken from the app's own English messages. */
const problemsCopy = messages.problems

/** A phone wide enough that a card keeps every action beside its name. */
const ROOMY_PHONE_WINDOW = { width: 490, height: 700 }

test.describe('problem actions, signed out', () => {
  test.use({ viewport: WIDE_BAR_WINDOW })

  test('asks a signed-out reader to sign in before putting a problem on a list, and opens no lists', async ({
    page,
  }) => {
    // The archive, its first card drawn in full
    await openArchive(page)

    // Clerk up to say nobody is signed in
    await waitForClerk(page)

    // The first card's button putting its problem on a list, pressed
    await page
      .locator(PROBLEM_CARD_ATTRIBUTE.anySelector)
      .first()
      .getByRole('button', { name: problemsCopy.addToList })
      .click()

    // The reader asked to sign in, told what for
    await expect(page.getByText(loginPromptFor(problemsCopy.addToListAuthReason))).toBeVisible()

    // And no lists opened beside the offer
    await expect(page.getByRole('dialog')).toHaveCount(0)
  })

  test('asks a signed-out reader to sign in from a folded card’s menu, and leaves the menu shut', async ({
    page,
  }) => {
    // A phone, where the card keeps its actions in its menu
    await page.setViewportSize(NARROW_BAR_WINDOW)
    await openArchive(page)

    // Clerk up to say nobody is signed in
    await waitForClerk(page)

    // The first card's menu, opened
    await page
      .locator(PROBLEM_CARD_ATTRIBUTE.anySelector)
      .first()
      .getByRole('button', { name: problemsCopy.moreActions })
      .click()

    // Its row putting the problem on a list, picked
    await page.getByRole('dialog').getByRole('button', { name: problemsCopy.addToList }).click()

    // The reader asked to sign in, told what for
    await expect(page.getByText(loginPromptFor(problemsCopy.addToListAuthReason))).toBeVisible()

    // And the menu shut, offering no lists
    await expect(page.getByRole('dialog')).toHaveCount(0)
  })
})

test.describe('problem actions on a narrowing card', () => {
  test("moves a card's actions into the card's own menu, and brings every one back", async ({
    page,
  }) => {
    // The archive in a window with room on a card for every action
    await page.setViewportSize(WIDE_BAR_WINDOW)
    await openArchive(page)

    // The first card
    const card = page.locator(PROBLEM_CARD_ATTRIBUTE.anySelector).first()

    // The card's own overflow menu
    const cardMenu = card.getByRole('button', { name: problemsCopy.moreActions })

    // The card's last action, the first to leave its header
    const shareButton = card.getByRole('button', { name: problemsCopy.share, exact: true })

    // Every action in the header, so no menu
    await expect(shareButton).toBeVisible()
    await expect(cardMenu).toHaveCount(0)

    // A window so narrow that the card's name leaves room for the menu alone
    await page.setViewportSize(NARROW_BAR_WINDOW)

    // The menu in place of the actions
    await expect(cardMenu).toBeVisible()
    await expect(shareButton).toHaveCount(0)

    // The menu, opened
    await cardMenu.click()

    // The menu's panel, offering the last action
    const panel = page.getByRole('dialog')
    await expect(panel.getByRole('button', { name: problemsCopy.share })).toBeVisible()

    // Escape pressed
    await page.keyboard.press('Escape')

    // The menu shut again
    await expect(panel).toHaveCount(0)

    // A wider phone, its actions as small as on the narrow one
    await page.setViewportSize(ROOMY_PHONE_WINDOW)

    // Every action back in the header, the menu gone
    await expect(shareButton).toBeVisible()
    await expect(cardMenu).toHaveCount(0)
  })
})
