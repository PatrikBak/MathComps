import { filtersCopy, openListsMenu } from './support/archive-filters'
import { PROBLEMS_PATH, stubUserLists } from './support/backend-routes'
import { searchAnswerWith, stubSearchAnswer } from './support/problem-actions'
import { waitForClerk } from './support/session'
import { expect, test } from './support/test'

/** The problem the archive holds. */
const PROBLEM = 'tst-2020-1'

test.describe('the sidebar dropdown picking which problems the library shows', () => {
  test('offers every row again when reopened after closing mid-way through naming a list', async ({
    page,
  }) => {
    // One list of the reader's, so the dropdown offers lists beside the whole library
    await stubUserLists(page, () => ({
      likedCount: 0,
      lists: [{ contentId: 'study-group', name: 'Study group', problemCount: 0, isShared: false }],
    }))

    // The problem, alone in the archive
    await stubSearchAnswer(page, searchAnswerWith({ [PROBLEM]: {} }))

    // Open the archive
    await page.goto(PROBLEMS_PATH)

    // Clerk up, so the dropdown knows the reader is signed in
    await waitForClerk(page)

    // The dropdown, opened on the whole library
    const panel = await openListsMenu(page, filtersCopy.allProblems)

    // A new list started
    await panel.getByRole('button', { name: filtersCopy.newList }).click()

    // The new list's name, typed halfway
    await panel.getByPlaceholder(filtersCopy.newListPlaceholder).fill('Hal')

    // A press somewhere else on the page
    await page.mouse.click(5, 5)

    // The dropdown closed, the name unfinished
    await expect(panel).toBeHidden()

    // The dropdown, opened again
    const reopened = await openListsMenu(page, filtersCopy.allProblems)

    // The whole library can be picked again
    await expect(reopened.getByRole('button', { name: filtersCopy.allProblems })).toBeEnabled()

    // The liked problems can be picked again
    await expect(
      reopened.getByRole('button', { name: `${filtersCopy.myFavorites} 0` })
    ).toBeEnabled()
  })
})
