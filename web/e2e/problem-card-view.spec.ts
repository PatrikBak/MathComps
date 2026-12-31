import { PROBLEM_CARD_ATTRIBUTE } from '@/components/features/problems/constants/problem-list-attributes'
import { URL_PARAMS } from '@/components/features/problems/utils/search-url-serialization'

import messages from '../messages/en.json'
import { comeBackByLink, locationParam } from './support/address'
import {
  barOverflowTrigger,
  NARROW_BAR_WINDOW,
  openArchive,
  WIDE_BAR_WINDOW,
} from './support/archive-filters'
import { PROBLEMS_PATH } from './support/backend-routes'
import { searchAnswerWith, stubSearchAnswer } from './support/problem-actions'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'

/** The copy the archive's cards and its bar read under, taken from the app's own English messages. */
const problemsCopy = messages.problems

test.describe('problem card views', () => {
  test.use({ viewport: WIDE_BAR_WINDOW })

  test('draws the cards compact, without what can be done to a problem, and keeps that over a reload', async ({
    page,
  }) => {
    // The archive, its first card drawn
    await openArchive(page)

    // The first card, drawn in full
    const firstCard = page.locator(PROBLEM_CARD_ATTRIBUTE.anySelector).first()

    // Its like button, one of what a full card offers
    const likeButton = firstCard.locator(`button[title="${problemsCopy.like}"]`)
    await expect(likeButton).toBeVisible()

    // The reader opens the bar's view menu
    await page.getByRole('button', { name: problemsCopy.cardView.label, exact: true }).click()

    // And asks for compact cards there
    await page.getByRole('menuitemradio', { name: problemsCopy.cardView.compact }).click()

    // The card drops what can be done to it
    await expect(likeButton).toHaveCount(0)

    // The page loaded again
    await page.reload()

    // The first card back after the reload
    await expect(firstCard).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // The view menu, opened again
    await page.getByRole('button', { name: problemsCopy.cardView.label, exact: true }).click()

    // Saying the cards are compact
    await expect(
      page.getByRole('menuitemradio', { name: problemsCopy.cardView.compact })
    ).toBeChecked()

    // The menu closed again
    await page.keyboard.press('Escape')

    // And still without the like button
    await expect(likeButton).toHaveCount(0)
  })

  test('keeps the cards compact when a link with a search brings the reader back', async ({
    page,
  }) => {
    // The archive, its first card drawn
    await openArchive(page)

    // The reader asks for compact cards in the bar's view menu
    await page.getByRole('button', { name: problemsCopy.cardView.label, exact: true }).click()
    await page.getByRole('menuitemradio', { name: problemsCopy.cardView.compact }).click()

    // The address says so
    await expect.poll(() => locationParam(page, URL_PARAMS.CARD_VIEW)).toBe('compact')

    // A link with a search brings them back from elsewhere
    await comeBackByLink(page, `${PROBLEMS_PATH}?${URL_PARAMS.SEARCH_TEXT}=chameleon`)

    // The list the link asks for
    const firstCard = page.locator(PROBLEM_CARD_ATTRIBUTE.anySelector).first()
    await expect(firstCard).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Its cards still without what can be done to a problem
    await expect(firstCard.locator(`button[title="${problemsCopy.like}"]`)).toHaveCount(0)

    // And the address says so again
    await expect
      .poll(() => locationParam(page, URL_PARAMS.CARD_VIEW), { timeout: SETTLE_TIMEOUT_MS })
      .toBe('compact')
  })

  test('moves what the bar has no room for into its overflow menu, compact cards included', async ({
    page,
  }) => {
    // A window with room for nothing on the bar beside the filters and the reset
    await page.setViewportSize(NARROW_BAR_WINDOW)
    await openArchive(page)

    // The first card's own overflow menu, which holds its actions at this width while the card is drawn in full
    const cardMenu = page
      .locator(PROBLEM_CARD_ATTRIBUTE.anySelector)
      .first()
      .getByRole('button', { name: problemsCopy.moreActions })
    await expect(cardMenu).toBeVisible()

    // No view menu on the bar, which has no room for it
    await expect(
      page.getByRole('button', { name: problemsCopy.cardView.label, exact: true })
    ).toHaveCount(0)

    // The reader opens the bar's overflow menu
    await barOverflowTrigger(page).click()

    // And asks for compact cards there
    await page.getByRole('menuitemradio', { name: problemsCopy.cardView.compact }).click()

    // The card drops what can be done to it
    await expect(cardMenu).toHaveCount(0)
  })

  test('hands the focus to the first technique a card reveals from the keyboard', async ({
    page,
  }) => {
    // A problem whose techniques are hidden
    await stubSearchAnswer(
      page,
      searchAnswerWith({
        'first-problem': {
          tags: [
            { slug: 'algebra', displayName: 'Algebra', tagType: 'area' },
            { slug: 'induction', displayName: 'Induction', tagType: 'technique' },
            { slug: 'invariants', displayName: 'Invariants', tagType: 'technique' },
          ],
        },
      })
    )

    // The archive, its card drawn
    await page.goto(PROBLEMS_PATH)

    // The chip revealing the card's techniques, where a key would reach it
    await page
      .getByRole('button', { name: new RegExp(problemsCopy.showTechniques) })
      .focus({ timeout: SETTLE_TIMEOUT_MS })

    // Pressed from the keyboard
    await page.keyboard.press('Enter')

    // The first technique it revealed, holding the focus
    await expect(page.getByRole('button', { name: 'Induction', exact: true })).toBeFocused()
  })
})
