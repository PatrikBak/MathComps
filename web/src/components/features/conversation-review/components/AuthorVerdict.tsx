import { MessageSquareQuote } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { TURN_REPORT_ICONS } from '@/components/features/defense/components/turn-report-icons'
import { replyNumber } from '@/components/features/defense/model/defense-conversation-model'
import {
  OUTCOME_KEYS,
  REPORT_CATEGORY_KEYS,
  reportKindOf,
} from '@/components/features/defense/model/defense-feedback-options'
import type {
  DefenseFeedback,
  DefenseReportCategory,
  DefenseTurnReport,
  StoredTurn,
  TurnReportKind,
} from '@/components/features/defense/model/defense-types'
import { LabelledSection } from '@/components/shared/components/LabelledSection'
import { entriesOf } from '@/components/shared/utils/collection-utils'

/**
 * Whether each way a report goes is filed with room for the author's own words, so one left without them says so.
 * Praise is a single tap that asks for none.
 */
const ASKS_FOR_WORDS: Record<TurnReportKind, boolean> = {
  praise: false,
  failures: true,
}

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

  // And each thing a report on a reply can say
  const categoryLabels = new Map<DefenseReportCategory, string>(
    entriesOf(REPORT_CATEGORY_KEYS).map(([category, labelKey]) => [category, tDefense(labelKey)])
  )

  // The verdict under its label, ruled off from what comes before it
  return (
    <div className="mt-4 border-t border-foreground/10 pt-3">
      <LabelledSection label={t('authorVerdict')}>
        {/* How the conversation left them */}
        {feedback !== null && (
          <p className="flex flex-wrap items-baseline gap-x-2 gap-y-1 text-sm">
            <MessageSquareQuote size={13} className="shrink-0 text-muted" aria-hidden="true" />
            <span className="text-foreground">{outcomeLabels.get(feedback.outcome)}</span>
            <span className="text-muted-foreground">
              {feedback.comment ?? t('authorNoComment')}
            </span>
          </p>
        )}

        {/* And what they said about particular replies */}
        {reports.map((report) => {
          // Which way the report goes
          const kind = reportKindOf(report)

          // The icon it is drawn with
          const Icon = TURN_REPORT_ICONS[kind]

          // Whether their own words show, or that they left them out where they were asked for
          const showsComment = report.comment !== null || ASKS_FOR_WORDS[kind]

          return (
            <p
              key={report.turnId}
              className="mt-1 flex flex-wrap items-baseline gap-x-2 gap-y-1 text-sm"
            >
              <Icon size={13} className="shrink-0 text-muted" aria-hidden="true" />
              <span className="text-foreground">
                {t('onTurn', {
                  sequence: replyNumber(turns.findIndex((turn) => turn.id === report.turnId)),
                })}
              </span>
              <span className="text-muted-foreground">
                {report.categories.map((category) => categoryLabels.get(category)).join(', ')}
              </span>
              {showsComment && (
                <span className="text-muted-foreground">
                  {report.comment ?? t('authorNoComment')}
                </span>
              )}
            </p>
          )
        })}
      </LabelledSection>
    </div>
  )
}
