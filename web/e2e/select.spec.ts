import {
  HARNESS_COPY,
  HARNESS_OPTIONS,
  HARNESS_ROUTE,
} from '@/app/[locale]/dev/select/select-harness'

import { isHangingUnder } from './support/interaction'
import { expect, test } from './support/test'

/** The dev page showing the house dropdowns with nothing around them, in English. */
const HARNESS_PATH = `/en${HARNESS_ROUTE}`

// The choices on offer: the second for the keyboard to reach, the third for a search to find
const [, KEYBOARD_PICK, SEARCH_PICK] = HARNESS_OPTIONS

/** The start of the searched choice's name, typed without its diacritic. */
const SEARCH_QUERY = 'zil'

test.describe('select', () => {
  test('opens its list under the button and picks from the keyboard', async ({ page }) => {
    // The harness
    await page.goto(HARNESS_PATH)

    // The plain dropdown's button, reading its placeholder
    const trigger = page.getByRole('button', { name: HARNESS_COPY.placeholder })

    // Opened from the keyboard, which lands on the first choice
    await trigger.focus()
    await page.keyboard.press('ArrowDown')

    // The list, hanging off the button
    await expect.poll(() => isHangingUnder(page.getByRole('listbox'), trigger)).toBe(true)

    // One choice further down
    await page.keyboard.press('ArrowDown')

    // Picked
    await page.keyboard.press('Enter')

    // The button now reads the pick, the list gone
    await expect(page.getByRole('button', { name: KEYBOARD_PICK.label })).toBeVisible()
    await expect(page.getByRole('listbox')).toHaveCount(0)
  })

  test('narrows its list to what was typed and picks a match', async ({ page }) => {
    // The harness
    await page.goto(HARNESS_PATH)

    // The searchable dropdown's input
    const input = page.getByRole('combobox', { name: HARNESS_COPY.searchLabel })

    // The start of the pick's name, typed without its diacritic
    await input.fill(SEARCH_QUERY)

    // The list
    const list = page.getByRole('listbox')

    // Hanging off the input and holding only the match
    await expect.poll(() => isHangingUnder(list, input)).toBe(true)
    await expect(list.getByRole('option')).toHaveText([SEARCH_PICK.label])

    // The match picked
    await list.getByRole('option', { name: SEARCH_PICK.label }).click()

    // The input now reads the pick, the list gone
    await expect(input).toHaveValue(SEARCH_PICK.label)
    await expect(list).toHaveCount(0)
  })
})
