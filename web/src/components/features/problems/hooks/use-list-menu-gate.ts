import { useAuth } from '@clerk/nextjs'
import { useTranslations } from 'next-intl'

import { useLoginPromptToast } from '@/hooks/use-login-prompt-toast'

/**
 * Lets only a signed-in reader into the menu putting a problem on their lists: a signed-out reader is asked to sign in
 * instead, and nothing happens until auth settles.
 *
 * @returns A function which opens the menu with the opener it is given, or asks the reader to sign in.
 */
export function useListMenuGate() {
  // Whether auth has settled, and whether anyone is signed in
  const { isLoaded, isSignedIn } = useAuth()

  // A function which asks the reader to sign in
  const showLoginPrompt = useLoginPromptToast()

  // Problems library translations
  const t = useTranslations('problems')

  // A function which opens the menu with the opener it is given, for a signed-in reader only
  const gateListMenu = (openMenu: () => void) => {
    // Nothing to decide until auth settles
    if (!isLoaded) return

    // A signed-out reader is asked to sign in instead
    if (!isSignedIn) {
      // The prompt, saying what the account is for
      showLoginPrompt({ reason: t('addToListAuthReason') })

      // The menu stays shut
      return
    }

    // Signed in: the menu opens
    openMenu()
  }

  // The gate
  return gateListMenu
}
