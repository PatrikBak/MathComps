'use client'

import { useCallbackRef } from '@mantine/hooks'
import { useTranslations } from 'next-intl'
import { toast } from 'sonner'

import { assertNever } from '@/components/shared/utils/assert-never'

import { reportKindOf } from '../model/defense-feedback-options'
import type { DefenseTurnReport, ReportedConversation } from '../model/defense-types'
import { useTurnReportWrites } from './use-turn-report-writes'

/**
 * Praising the examiner's replies.
 */
type UseDefensePraiseResult = {
  /** Praises the named reply, or takes the praise back when it already stands. */
  toggle: (turnId: string) => void
}

/**
 * Praising one of the examiner's replies with a single tap, and taking it back with another. The transcript
 * shows each tap at once, and goes back to what it showed when the write is refused. A tap while any write
 * about the replies is still out does nothing.
 *
 * Praise is a report of its own, so it replaces whatever the student held against the reply, and taking it back
 * leaves the reply carrying nothing. Praise that replaced a complaint warns once it lands, offering to put the
 * complaint back.
 *
 * @param conversation - The open conversation and what the student already said about its replies.
 *
 * @returns The toggle.
 */
export function useDefensePraise(conversation: ReportedConversation): UseDefensePraiseResult {
  // Defense-surface copy
  const t = useTranslations('defense')

  // Shared action labels
  const tActions = useTranslations('ui.actions')

  // Putting a report on a reply and taking it back off
  const reportWrites = useTurnReportWrites()

  // A function which puts a report on a reply, or takes the reply's report off when handed null: on screen at
  // once, then on the record. A refused write shows the reply as it stood again
  const write = (
    sessionId: string,
    turnId: string,
    next: DefenseTurnReport | null,
    onLanded?: () => void
  ) => {
    // What the reply carries now, kept so a refused write can show it again
    const standing = conversation.reports.get(turnId)

    // A function which shows the reply as it stood before the write
    const putBack = () =>
      // Carrying nothing again when nothing stood, and what stood otherwise
      standing === undefined
        ? conversation.clearReport(sessionId, turnId)
        : conversation.setReport(sessionId, standing)

    // What happens once the write lands or is refused
    const handlers = { onSuccess: onLanded, onError: putBack }

    // Nothing to carry, so the report comes off
    if (next === null) {
      // Off the screen at once
      conversation.clearReport(sessionId, turnId)

      // And off the record
      reportWrites.withdraw({ sessionId, turnId }, handlers)

      // Nothing to put on in its place
      return
    }

    // A report to carry, shown at once
    conversation.setReport(sessionId, next)

    // And put on the record, replacing whatever stood
    reportWrites.put(
      { sessionId, turnId, categories: next.categories, comment: next.comment ?? '' },
      handlers
    )
  }

  // A function which puts back a complaint the praise replaced, going by the conversation as it stands when the
  // student asks, however long after the warning went up
  const restoreComplaint = useCallbackRef((sessionId: string, complaint: DefenseTurnReport) => {
    // A write about the replies is still out, and putting the complaint back now could leave the screen and the
    // record disagreeing, so it stays off
    if (reportWrites.isWriting) {
      return
    }

    // Back on its reply, replacing whatever the reply carries now
    write(sessionId, complaint.turnId, complaint)
  })

  // A function which warns the student that praise replaced their complaint, offering to put it back
  const warnReplaced = (sessionId: string, complaint: DefenseTurnReport) =>
    toast.warning(t('praiseReplacedComplaint'), {
      action: { label: tActions('undo'), onClick: () => restoreComplaint(sessionId, complaint) },
    })

  // A function which praises the named reply, or takes back the praise standing on it
  const toggle = (turnId: string) => {
    // Nothing saved to praise a reply in
    if (conversation.currentSessionId === null) {
      return
    }

    // A write about the replies is still out. Each tap puts back what the reply showed when it was made, which
    // is only what the record holds while nothing else is on its way, so the tap is dropped
    if (reportWrites.isWriting) {
      return
    }

    // The conversation the reply was given in, which the student may have left by the time the write lands
    const sessionId = conversation.currentSessionId

    // Praise on its own, which is all a praise report holds
    const praise: DefenseTurnReport = { turnId, categories: ['praise'], comment: null }

    // What the reply carries now
    const standing = conversation.reports.get(turnId)

    // Carrying nothing, so the tap praises it
    if (standing === undefined) {
      // Praise on the reply
      write(sessionId, turnId, praise)

      // With nothing it replaced to warn about
      return
    }

    // Carrying a report, which goes one way or the other
    const standingKind = reportKindOf(standing)

    // What the tap does turns on which way the standing report goes
    switch (standingKind) {
      // Praised already, so the tap takes the praise back
      case 'praise':
        write(sessionId, turnId, null)
        break

      // A complaint, which the praise replaces, warning once it lands
      case 'failures':
        write(sessionId, turnId, praise, () => warnReplaced(sessionId, standing))
        break

      // Every kind is handled above
      default:
        assertNever(standingKind)
    }
  }

  // The toggle
  return { toggle }
}
