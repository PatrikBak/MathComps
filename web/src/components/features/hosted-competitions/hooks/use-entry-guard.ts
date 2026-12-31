'use client'

import { useSearchParams } from 'next/navigation'
import { useLocale, useTranslations } from 'next-intl'
import { useCallback, useEffect, useRef } from 'react'
import { toast } from 'sonner'

import { assertNever } from '@/components/shared/utils/assert-never'
import { mergeOwnedParams, replaceQuery } from '@/components/shared/utils/url-utils'
import { useCurrentUrl } from '@/hooks/use-current-url'
import { useLoginPromptToast } from '@/hooks/use-login-prompt-toast'
import type { Locale } from '@/i18n/i18n'
import { ROUTES } from '@/i18n/i18n'
import { useRouter } from '@/i18n/navigation'

import { entryBlockerFor, type EntryReader } from '../model/entry-reader'
import { isCompetitionAddressedBy } from '../model/hosted-competition-state'
import type { HostedCompetitionGroup, PendingEntry } from '../model/hosted-competition-types'

/**
 * The query parameter a press carries across a sign-in, naming the competition to come back to.
 */
const ENTRY_INTENT_PARAM = 'enter'

/**
 * Parameters for {@link useEntryGuard}.
 */
type UseEntryGuardParams = {
  /** Who is reading, and what is known about them. */
  reader: EntryReader
  /** Every group on screen. */
  groups: HostedCompetitionGroup[]
  /** Whether this reader prepares competitions. */
  preparesCompetitions: boolean
  /** Asks the reader about a competition, only ever somebody who can actually enter it. */
  openDialog: (pending: PendingEntry) => void
  /** Which competition a press before a sign-in was aimed at, if the return URL carried one. */
  entryIntentSlug: string | undefined
  /**
   * Whether the list has actually arrived.
   *
   * Its own flag rather than a non-empty list of groups: a program with nothing scheduled is a real answer
   * and an empty one, and reading emptiness as "still coming" would leave the intent in the address.
   */
  hasView: boolean
}

/**
 * What pressing Enter turns into, given what the reader still owes on the group they pressed.
 *
 * One press and several endings: the entry's own question, a prompt for an account, or a prompt for the
 * profile fields. Neither prompt navigates; each is a toast carrying the action.
 *
 * What is owed is read at the press rather than for the page, since the practice group asks less of a
 * student than a graded one does.
 *
 * A press made before signing in is carried across it and answered on the way back, so the reader lands on
 * the question they pressed rather than on the list they pressed it from.
 *
 * @param params - What is in the way, what is on screen, and where an unblocked press goes.
 *
 * @returns The call every entry press goes through.
 */
export function useEntryGuard({
  reader,
  groups,
  preparesCompetitions,
  openDialog,
  entryIntentSlug,
  hasView,
}: UseEntryGuardParams): (pending: PendingEntry) => void {
  // Competitions copy
  const t = useTranslations('competitions')

  // The reader's language
  const locale = useLocale() as Locale

  // The shared sign-in prompt
  const showLoginPrompt = useLoginPromptToast()

  // The way to the profile, for a reader who has an account but has not finished filling it in
  const router = useRouter()

  // The page to come back to, which the intent is appended to
  const { getCurrentUrl } = useCurrentUrl()

  // A function which answers one press, given what the reader still owes
  const guard = useCallback(
    (pending: PendingEntry) => {
      // What the group they pressed asks of them
      const blocker = entryBlockerFor(reader, pending.group, preparesCompetitions)

      switch (blocker) {
        // No account yet, so the press goes to one and brings this same competition back with it
        case 'signIn': {
          // This page as it stands, fragment included
          const returnUrl = new URL(getCurrentUrl(), window.location.origin)

          // The competition pressed, named on the way back
          returnUrl.searchParams.set(ENTRY_INTENT_PARAM, pending.competition.slug[locale])

          // Ask for the account, naming the competition to come back to
          showLoginPrompt({
            reason: t('entryAuthReason'),
            redirectUrl: `${returnUrl.pathname}${returnUrl.search}${returnUrl.hash}`,
          })

          // The press is answered on the way back rather than here
          return
        }

        // An account, but not the fields a published result would have to name them by
        case 'profile': {
          // The header's own sentence, minus the link inside it, the toast's action carrying that
          // destination instead
          const message = t.rich('readiness.profileNeeded', { link: (chunks) => chunks })

          // Ask for the fields, with the way to them on the toast
          toast.warning(message, {
            action: {
              label: t('readiness.profileLink'),
              onClick: () => router.push(ROUTES.PROFILE),
            },
          })

          // Nothing opens until the profile has what a result would name them by
          return
        }

        // Nothing in the way, so the press reaches the entry's own question
        case null:
          openDialog(pending)

          // Which is the whole answer
          return

        // Still being settled, which no press reaches: the list is held until it lands
        case undefined:
          return

        // Every answer is handled above
        default:
          return assertNever(blocker)
      }
    },
    [preparesCompetitions, getCurrentUrl, locale, openDialog, reader, router, showLoginPrompt, t]
  )

  // Whether the press carried across the sign-in has been answered, so it is answered once. A step back onto the
  // sign-in page carries it here again
  const hasResumed = useRef(false)

  // The address's query parameters
  const searchParams = useSearchParams()

  // Answering the press the reader made before they had an account, now that they have one
  useEffect(() => {
    // Nothing to answer unless the address carries the press. A step back through history can hand the page an intent
    // its address has dropped already
    if (entryIntentSlug === undefined || !searchParams.has(ENTRY_INTENT_PARAM)) {
      return
    }

    // Neither the rows nor who is reading has landed, so there is nothing to answer with yet
    if (reader.kind === 'unknown' || !hasView) {
      return
    }

    // Drop the press from the address, so a reload is not the same press again
    replaceQuery(mergeOwnedParams('', [ENTRY_INTENT_PARAM]))

    // A press answered already
    if (hasResumed.current) {
      return
    }

    // The press answered from here on, whatever comes of it below
    hasResumed.current = true

    // Whichever competition was pressed, if it is still on the page
    const group = groups.find((candidate) =>
      candidate.competitions.some((competition) =>
        isCompetitionAddressedBy(competition, entryIntentSlug)
      )
    )
    const competition = group?.competitions.find((candidate) =>
      isCompetitionAddressedBy(candidate, entryIntentSlug)
    )

    // The competition may have closed while they were signing in
    if (group !== undefined && competition !== undefined) {
      guard({ group, competition })
    }
  }, [reader, groups, entryIntentSlug, guard, hasView, searchParams])

  // The call every entry press goes through
  return guard
}
