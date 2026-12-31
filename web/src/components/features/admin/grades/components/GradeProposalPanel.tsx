'use client'

import { useTranslations } from 'next-intl'

import type { RenderTurnLink } from '@/components/features/conversation-review/components/ConversationDialogBody'
import { LabelledSection } from '@/components/shared/components/LabelledSection'
import { ScrollRegion } from '@/components/shared/components/ScrollRegion'
import { MATHILDA_NAME } from '@/constants/mathilda'

import type {
  EarnedProposalItem,
  GradeProposal,
  ProposalItem,
  SchemeChange,
} from '../model/grade-proposal-types'
import { EnglishText } from './EnglishText'
import { GradeSchemeButton } from './GradeSchemeButton'

/**
 * Props for the {@link GradeProposalPanel} component.
 */
type GradeProposalPanelProps = {
  /** What the AI suggests. */
  proposal: GradeProposal
  /** Draws the link which jumps to a turn the suggestion rests on. */
  renderTurnLink: RenderTurnLink
  /** Takes a change of the marking scheme still new to the grader, as they open it. */
  onNewSchemeSeen: (change: SchemeChange) => void
}

/**
 * What the AI suggests for one grade: how the solution went, the mark with the scheme it was given by, what the
 * grader has to decide, what the solution earns and misses, ideas for what to tell the student and where Mathilda
 * could have done better. It is there to be read: a grader gives the mark and writes to the student themself.
 */
export function GradeProposalPanel({
  proposal,
  renderTurnLink,
  onNewSchemeSeen,
}: GradeProposalPanelProps) {
  // AI suggestion copy
  const t = useTranslations('admin.grades.proposal')

  // Review note copy, which names the ways a reply goes wrong
  const tNotes = useTranslations('conversationReview.notes')

  return (
    <ScrollRegion label={t('region')} className="flex-1 space-y-5 px-5 py-4">
      {/* The summary */}
      <LabelledSection label={t('summary')}>
        <EnglishText content={proposal.summary} />
      </LabelledSection>

      {/* The suggested mark, with the scheme it was given by */}
      <div className="space-y-2">
        <p className="text-sm font-semibold tabular-nums text-foreground">
          {t('suggests', { mark: proposal.mark, help: proposal.help })}
        </p>

        <GradeSchemeButton
          scheme={proposal.scheme}
          newerScheme={proposal.newerScheme}
          onNewSchemeSeen={onNewSchemeSeen}
        />
      </div>

      {/* What the grader has to decide */}
      {proposal.needsDecision !== null && (
        <LabelledSection label={t('needsDecision')}>
          <EnglishText content={proposal.needsDecision} />
        </LabelledSection>
      )}

      {/* The student's own points */}
      <ItemSection
        label={t('theirWork')}
        items={proposal.theirWork}
        renderTurnLink={renderTurnLink}
      />

      {/* The points that came from Mathilda */}
      <ItemSection
        label={t('examinerHelp')}
        items={proposal.examinerHelp}
        renderTurnLink={renderTurnLink}
      />

      {/* What is missing */}
      <ItemSection label={t('missing')} items={proposal.missing} renderTurnLink={renderTurnLink} />

      {/* The ideas for feedback */}
      {proposal.feedbackIdeas !== null && (
        <LabelledSection label={t('feedbackIdeas')}>
          <EnglishText content={proposal.feedbackIdeas} />
        </LabelledSection>
      )}

      {/* The remarks on Mathilda */}
      {proposal.remarks.length > 0 && (
        <LabelledSection label={MATHILDA_NAME}>
          <ul className="flex flex-col gap-3">
            {proposal.remarks.map((remark, index) => (
              <li key={index}>
                {/* The way the reply went wrong */}
                <p className="text-sm font-medium text-foreground">
                  {tNotes(`categories.${remark.category}`)}
                </p>

                <EnglishText content={remark.text} />

                {renderTurnLink(remark.turn)}
              </li>
            ))}
          </ul>
        </LabelledSection>
      )}
    </ScrollRegion>
  )
}

/**
 * Props for the {@link ItemSection} component.
 */
type ItemSectionProps = {
  /** What the section is called. */
  label: string
  /** What the section lists. */
  items: readonly (EarnedProposalItem | ProposalItem)[]
  /** Draws the link which jumps to a turn an item rests on. */
  renderTurnLink: RenderTurnLink
}

/**
 * One list of the suggestion, each item with its points where it earns any, what it says and the turns it rests
 * on. Nothing is drawn for an empty list.
 */
function ItemSection({ label, items, renderTurnLink }: ItemSectionProps) {
  // Nothing to list
  if (items.length === 0) return null

  return (
    <LabelledSection label={label}>
      <ul className="flex flex-col gap-3">
        {items.map((item, index) => (
          // The points keep a column of their own, empty where there are none, so every text starts at one place
          <li key={index} className="grid grid-cols-[1rem_minmax(0,1fr)] gap-x-2">
            <span className="text-sm font-semibold tabular-nums text-foreground">
              {'points' in item ? item.points : null}
            </span>

            <div>
              <EnglishText content={item.text} />

              {/* The turns it rests on */}
              <div className="flex flex-wrap gap-x-3">{item.turns.map(renderTurnLink)}</div>
            </div>
          </li>
        ))}
      </ul>
    </LabelledSection>
  )
}
