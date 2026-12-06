import messages from '../messages/en.json'
import { recordWrites, refuse } from './support/backend-routes'
import {
  actionsButton,
  ALGEBRA,
  cardOf,
  FIRST,
  holdReads,
  isProposalWrite,
  openPool,
  PER_CATEGORY_BEAUTY_TOP,
  PER_CATEGORY_DIFFICULTY_TOP,
  SELECTION_ENDPOINT,
  selectionText,
  STANDARD_TOP,
  stubSelection,
} from './support/problem-selection'
import {
  CATEGORY_LABELS,
  categoryDifficulty,
  fillShare,
  pressStep,
  ratingsCopy,
  ratingsMark,
  scoreBar,
  stepOnPage,
} from './support/selection-ratings'
import { sliderTexts } from './support/sliders'
import { expect, test } from './support/test'

test.describe('rating a problem', () => {
  test("gives scores from a card's menu, which stays open, and shows the card's count of raters", async ({
    page,
  }) => {
    // A reviewer whose pool's first problem nobody has rated
    await stubSelection(page, 'selection')

    // Every write the page sends to a problem
    const writes = recordWrites(page, isProposalWrite)

    // The pool
    await openPool(page)

    // No count on the card while nobody has rated it
    await expect(ratingsMark(page, FIRST, 0)).toHaveCount(0)

    // The menu on the problem's card
    await actionsButton(cardOf(page, FIRST), FIRST).click()

    // A beauty of 3.5, the left half of the box holding 4
    await pressStep(scoreBar(page, ratingsCopy.beauty), 3.5, STANDARD_TOP)

    // A difficulty of 2 straight after, the first write possibly still out
    await pressStep(scoreBar(page, ratingsCopy.difficulty), 2, STANDARD_TOP)

    // The beauty and the difficulty given, the menu still open
    await expect(scoreBar(page, ratingsCopy.beauty)).toHaveAttribute('aria-valuenow', '3.5')
    await expect(scoreBar(page, ratingsCopy.difficulty)).toHaveAttribute('aria-valuenow', '2')

    // Each write stating the whole rating as it then stood, the second keeping the first's beauty
    await expect
      .poll(() => writes().map((write) => [write.method(), write.url(), write.postDataJSON()]))
      .toEqual([
        [
          'PUT',
          `${SELECTION_ENDPOINT}/proposals/${FIRST.id}/rating`,
          { beauty: 3.5, difficulties: [] },
        ],
        [
          'PUT',
          `${SELECTION_ENDPOINT}/proposals/${FIRST.id}/rating`,
          { beauty: 3.5, difficulties: [{ category: null, score: 2 }] },
        ],
      ])

    // The menu, closed from the keyboard
    await page.keyboard.press('Escape')

    // The card counting one reviewer, the reader
    await expect(ratingsMark(page, FIRST, 1)).toBeVisible()
  })

  test("gives a difficulty per category from a card's menu, each bar running to its own scale's top, and writes the difficulties in the order the categories run", async ({
    page,
  }) => {
    // An organization rating a difficulty per category, whose algebra problem the reader rated on its beauty at 3, the
    // elementary category at 2 and C at 5
    await stubSelection(page, 'ratedPerCategory')

    // Every write the page sends to a problem
    const writes = recordWrites(page, isProposalWrite)

    // The pool
    await openPool(page)

    // The menu on the problem's card
    await actionsButton(cardOf(page, ALGEBRA), ALGEBRA).click()

    // The beauty's bar, running to the organization's top for beauty
    await expect(scoreBar(page, ratingsCopy.beauty)).toHaveAttribute(
      'aria-valuemax',
      String(PER_CATEGORY_BEAUTY_TOP)
    )

    // The difficulties under their own heading
    const difficulties = page.getByRole('group', { name: ratingsCopy.difficulty })

    // A bar per category under the difficulty heading
    await expect(difficulties.getByRole('slider')).toHaveCount(CATEGORY_LABELS.length)

    // Each category's bar, named with its category
    for (const category of CATEGORY_LABELS) {
      // Running to the category's top
      await expect(scoreBar(difficulties, categoryDifficulty(category))).toHaveAttribute(
        'aria-valuemax',
        String(PER_CATEGORY_DIFFICULTY_TOP)
      )
    }

    // The reader's scores on the elementary category's bar and C's, none on the rest
    await expect
      .poll(() => sliderTexts(difficulties))
      .toEqual(['2.0', ratingsCopy.noScore, ratingsCopy.noScore, '5.0'])

    // C's top, pressed
    await pressStep(
      scoreBar(page, categoryDifficulty('C')),
      PER_CATEGORY_DIFFICULTY_TOP,
      PER_CATEGORY_DIFFICULTY_TOP
    )

    // The intermediate category's bar, which runs before C
    const intermediate = scoreBar(
      page,
      categoryDifficulty(messages.competitionCategories.intermediate)
    )

    // 4.5 on the intermediate category's bar
    await pressStep(intermediate, 4.5, PER_CATEGORY_DIFFICULTY_TOP)

    // Each bar on its score afterwards
    await expect
      .poll(() => sliderTexts(difficulties))
      .toEqual(['2.0', '4.5', ratingsCopy.noScore, '6.0'])

    // The intermediate bar filled to 4.5 of its 6
    await expect.poll(() => fillShare(intermediate)).toBeCloseTo(0.75)

    // Each write stating the whole rating, its difficulties in the order the categories run
    await expect
      .poll(() => writes().map((write) => write.postDataJSON()))
      .toEqual([
        {
          beauty: 3,
          difficulties: [
            { category: 'elementary', score: 2 },
            { category: 'C', score: PER_CATEGORY_DIFFICULTY_TOP },
          ],
        },
        {
          beauty: 3,
          difficulties: [
            { category: 'elementary', score: 2 },
            { category: 'intermediate', score: 4.5 },
            { category: 'C', score: PER_CATEGORY_DIFFICULTY_TOP },
          ],
        },
      ])
  })

  test('moves a score a tenth with the arrows beside it, the menu staying open', async ({
    page,
  }) => {
    // A reviewer whose pool's first problem nobody has rated
    await stubSelection(page, 'selection')

    // Every write the page sends to a problem
    const writes = recordWrites(page, isProposalWrite)

    // The pool
    await openPool(page)

    // The menu on the problem's card
    await actionsButton(cardOf(page, FIRST), FIRST).click()

    // A beauty of 3.5 from the bar
    await pressStep(scoreBar(page, ratingsCopy.beauty), 3.5, STANDARD_TOP)

    // The arrow raising the beauty a tenth
    const raise = page.getByRole('button', {
      name: selectionText('ratings.raiseScore', { aspect: ratingsCopy.beauty }),
    })

    // Pressed twice
    await raise.click()
    await raise.click()

    // On 3.7, the menu still open
    await expect(scoreBar(page, ratingsCopy.beauty)).toHaveAttribute('aria-valuenow', '3.7')

    // Each tenth written
    await expect
      .poll(() => writes().map((write) => write.postDataJSON()))
      .toEqual([
        { beauty: 3.5, difficulties: [] },
        { beauty: 3.6, difficulties: [] },
        { beauty: 3.7, difficulties: [] },
      ])
  })

  test('takes a score back with the cross beside it, and the rating with its last score', async ({
    page,
  }) => {
    // A reviewer who gave the algebra problem a beauty of 5 and a difficulty of 2, beside another reviewer's rating
    await stubSelection(page, 'selection')

    // Every write the page sends to a problem
    const writes = recordWrites(page, isProposalWrite)

    // The pool
    await openPool(page)

    // The menu on the problem's card
    await actionsButton(cardOf(page, ALGEBRA), ALGEBRA).click()

    // The reader's scores on the bars
    await expect(scoreBar(page, ratingsCopy.beauty)).toHaveAttribute('aria-valuenow', '5')
    await expect(scoreBar(page, ratingsCopy.difficulty)).toHaveAttribute('aria-valuenow', '2')

    // The beauty's cross
    await page
      .getByRole('button', {
        name: selectionText('ratings.clearScore', { aspect: ratingsCopy.beauty }),
      })
      .click()

    // Given no more, the difficulty still standing
    await expect(scoreBar(page, ratingsCopy.beauty)).toHaveAttribute(
      'aria-valuetext',
      ratingsCopy.noScore
    )
    await expect(scoreBar(page, ratingsCopy.difficulty)).toHaveAttribute('aria-valuenow', '2')

    // Then the difficulty's cross
    await page
      .getByRole('button', {
        name: selectionText('ratings.clearScore', { aspect: ratingsCopy.difficulty }),
      })
      .click()

    // Given no more either
    await expect(scoreBar(page, ratingsCopy.difficulty)).toHaveAttribute(
      'aria-valuetext',
      ratingsCopy.noScore
    )

    // Written as the difficulty alone, then as a rating scoring nothing, which takes the reader's rating back
    await expect
      .poll(() => writes().map((write) => write.postDataJSON()))
      .toEqual([
        { beauty: null, difficulties: [{ category: null, score: 2 }] },
        { beauty: null, difficulties: [] },
      ])

    // The menu, closed from the keyboard
    await page.keyboard.press('Escape')

    // The card counting the other reviewer alone
    await expect(ratingsMark(page, ALGEBRA, 1)).toBeVisible()
  })

  test('sets the step a drag along a bar lets go on, with one write', async ({ page }) => {
    // A reviewer whose pool's first problem nobody has rated
    await stubSelection(page, 'selection')

    // Every write the page sends to a problem
    const writes = recordWrites(page, isProposalWrite)

    // The pool
    await openPool(page)

    // The menu on the problem's card
    await actionsButton(cardOf(page, FIRST), FIRST).click()

    // The beauty's bar
    const bar = scoreBar(page, ratingsCopy.beauty)

    // The steps the drag presses on and lets go on, once the menu has settled
    const [from, to] = [
      await stepOnPage(bar, 1, STANDARD_TOP),
      await stepOnPage(bar, 4.5, STANDARD_TOP),
    ]

    // Pressed on the lowest step
    await page.mouse.move(from.x, from.y)
    await page.mouse.down()

    // Dragged along to 4.5, the press still held
    await page.mouse.move(to.x, to.y, { steps: 8 })

    // The bar filled to the step under the pointer, nine tenths of the way
    await expect.poll(() => fillShare(bar)).toBeCloseTo(0.9)

    // Nothing written while the press is held
    expect(writes()).toHaveLength(0)

    // Let go
    await page.mouse.up()

    // The bar on 4.5, the step let go on
    await expect(bar).toHaveAttribute('aria-valuenow', '4.5')

    // Written once, as the step let go on
    await expect
      .poll(() => writes().map((write) => write.postDataJSON()))
      .toEqual([{ beauty: 4.5, difficulties: [] }])
  })

  test('puts a bar back on the score the backend holds when it refuses the write', async ({
    page,
  }) => {
    // A reviewer who gave the algebra problem a beauty of 5 and a difficulty of 2
    await stubSelection(page, 'selection')

    // Where the problem's rating is written
    const ratingAddress = `${SELECTION_ENDPOINT}/proposals/${ALGEBRA.id}/rating`

    // Every write of the rating refused
    await page.route(ratingAddress, (route) => refuse(route, 400, 'ProposalRatingValue'))

    // The pool
    await openPool(page)

    // The menu on the problem's card
    await actionsButton(cardOf(page, ALGEBRA), ALGEBRA).click()

    // Every read held from here, so the page has only the refusal to go on
    const releaseReads = await holdReads(page)

    // The refusal, once it comes
    const refused = page.waitForResponse(ratingAddress)

    // A beauty of 3 from the bar
    await pressStep(scoreBar(page, ratingsCopy.beauty), 3, STANDARD_TOP)

    // Refused
    await refused

    // The bar back on the 5 the backend holds
    await expect(scoreBar(page, ratingsCopy.beauty)).toHaveAttribute('aria-valuenow', '5')

    // The reads let through again
    releaseReads()
  })
})
