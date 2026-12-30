'use client'

import { useTranslations } from 'next-intl'

import type { RenderTurnLink } from '@/components/features/conversation-review/components/ConversationDialogBody'
import { LabelledSection } from '@/components/shared/components/LabelledSection'
import { LinkDisclosure } from '@/components/shared/components/LinkDisclosure'
import { RichMathEditorRenderer } from '@/components/shared/components/rich-math-editor/components/RichMathEditorRenderer'
import { ScrollRegion } from '@/components/shared/components/ScrollRegion'
import { cn } from '@/components/shared/utils/css-utils'
import { MATHILDA_NAME } from '@/constants/mathilda'

import type { EarnedProposalItem, GradeProposal, ProposalItem } from '../model/grade-proposal-types'

/**
 * Props for the {@link GradeProposalPanel} component.
 */
type GradeProposalPanelProps = {
  /** What the AI suggests. */
  proposal: GradeProposal
  /** Draws the link which jumps to a turn the suggestion rests on. */
  renderTurnLink: RenderTurnLink
}

/**
 * What the AI suggests for one grade: what the grader has to decide, the scheme it graded by, what the solution
 * earns and misses, ideas for what to tell the student and where Mathilda could have done better. It is there to
 * be read: a grader gives the mark and writes to the student themself.
 */
export function GradeProposalPanel({ proposal, renderTurnLink }: GradeProposalPanelProps) {
  // AI suggestion copy
  const t = useTranslations('admin.grades.proposal')

  // Review note copy, which names the ways a reply goes wrong
  const tNotes = useTranslations('conversationReview.notes')

  return (
    <ScrollRegion label={t('region')} className="flex-1 space-y-5 px-5 py-4">
      {/* What the grader has to decide */}
      {proposal.needsDecision !== null && (
        <LabelledSection label={t('needsDecision')}>
          <EnglishText content={proposal.needsDecision} />
        </LabelledSection>
      )}

      {/* The marking scheme */}
      <LinkDisclosure label={t('scheme')}>
        <EnglishText content={proposal.scheme.text} />
      </LinkDisclosure>

      {/* The summary */}
      <LabelledSection label={t('summary')}>
        <EnglishText content={proposal.summary} />
      </LabelledSection>

      {/* The suggested mark */}
      <p className="text-sm font-semibold tabular-nums text-foreground">
        {t('suggests', { mark: proposal.mark, help: proposal.help })}
      </p>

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

/**
 * Props for the {@link EnglishText} component.
 */
type EnglishTextProps = {
  /** The text, as markdown with math. */
  content: string
}

/**
 * A piece of what the AI wrote, which is in English whatever language the page is in.
 */
function EnglishText({ content }: EnglishTextProps) {
  // The text marked as English
  return (
    <div
      lang="en"
      className={cn(
        'text-sm text-muted-foreground',
        // A list line which wraps stays clear of its bullet
        '[&_:is(ul,ol)]:list-outside [&_:is(ul,ol)]:pl-5'
      )}
    >
      <RichMathEditorRenderer content={content} />
    </div>
  )
}
