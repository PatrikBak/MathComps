import { ROUTES } from '@/i18n/i18n'

import messages from '../messages/en.json'
import { stubNamedReader } from './support/comments'
import { SETTLE_TIMEOUT_MS, test } from './support/test'

/** The copy the profile page reads under, taken from the app's own English messages. */
const profileCopy = messages.profile

test.describe('the profile page', () => {
  test('offers a new photo from the keyboard, the avatar a button saying so', async ({ page }) => {
    // A reader with a name
    await stubNamedReader(page)

    // Their profile
    await page.goto(`/en${ROUTES.PROFILE}`)

    // The avatar, named for what pressing it does
    const avatar = page.getByRole('button', { name: profileCopy.changeAvatar })

    // Focused, where a key would reach it
    await avatar.focus({ timeout: SETTLE_TIMEOUT_MS })

    // The file chooser, listened for before the key that opens it
    const chooser = page.waitForEvent('filechooser')

    // Pressed from the keyboard
    await page.keyboard.press('Enter')

    // The file chooser open
    await chooser
  })
})
