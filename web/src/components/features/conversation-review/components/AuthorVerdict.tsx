import { Flag, MessageSquareQuote } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { replyNumber } from '@/components/features/defense/model/defense-conversation-model'
import {
  FAILURE_CATEGORY_KEYS,
  OUTCOME_KEYS,
} from '@/components/features/defense/model/defense-feedback-options'
import type {
  DefenseFeedback,
  DefenseReportCategory,
  DefenseTurnReport,
  StoredTurn,
} from '@/components/features/defense/model/defense-types'
import { entriesOf } from '@/components/shared/utils/collection-utils'

/**
 * Props for the {@link AuthorVerdict} component.
 */
type AuthorVerdictProps = {
  /** What its author said about the conversation as a whole; null when they said nothing. */
  feedback: DefenseFeedback | null
  /** What they said about individual replies. */
  reports: DefenseTurnReport[]
  /** The conversation in order, which the reported replies are numbered against. */
  turns: StoredTurn[]
}

/**
 * What its author made of the conversation, read back at the end of it.
 *
 * The answers are named with the very keys the author picked from, so the reviewer reads the same words the
 * author chose rather than a second wording of them that could drift. It sits under the transcript because
 * that is where the author themself was asked, and it renders nothing when they said nothing.
 */
export function AuthorVerdict({ feedback, reports, turns }: AuthorVerdictProps) {
  // Shared conversation-dialog copy
  const t = useTranslations('conversationReview')

  // Defense-surface copy, which is where the answers the author picked from are worded
  const tDefense = useTranslations('defense')

  // Nothing to read back
  if (feedback === null && reports.length === 0) return null

  // What each outcome is called, as the author saw it
  const outcomeLabels = new Map(
    entriesOf(OUTCOME_KEYS).map(([outcome, labelKey]) => [outcome, tDefense(labelKey)])
  )

  // And each of the ways a reply can go wrong
  const categoryLabels = new Map<DefenseReportCategory, string>(
    entriesOf(FAILURE_CATEGORY_KEYS).map(([category, labelKey]) => [category, tDefense(labelKey)])
  )

  return (
    <section className="mt-4 border-t border-foreground/10 pt-3">
      {/* Section heading */}
      <h3 className="mb-2 text-[11px] font-bold uppercase tracking-wide text-muted">
        {t('authorVerdict')}
      </h3>

      {/* How the conversation left them */}
      {feedback !== null && (
        <p className="flex flex-wrap items-baseline gap-x-2 gap-y-1 text-sm">
          <MessageSquareQuote size={13} className="shrink-0 text-muted" aria-hidden="true" />
          <span className="text-foreground">{outcomeLabels.get(feedback.outcome)}</span>
          <span className="text-muted-foreground">{feedback.comment ?? t('authorNoComment')}</span>
        </p>
      )}

      {/* And what they said about particular replies */}
      {reports.map((report) => (
        <p
          key={report.turnId}
          className="mt-1 flex flex-wrap items-baseline gap-x-2 gap-y-1 text-sm"
        >
          <Flag size={13} className="shrink-0 text-muted" aria-hidden="true" />
          <span className="text-foreground">
            {t('onTurn', {
              sequence: replyNumber(turns.findIndex((turn) => turn.id === report.turnId)),
            })}
          </span>
          <span className="text-muted-foreground">
            {report.categories.map((category) => categoryLabels.get(category)).join(', ')}
          </span>
          <span className="text-muted-foreground">{report.comment ?? t('authorNoComment')}</span>
        </p>
      ))}
    </section>
  )
}
