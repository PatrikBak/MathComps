import React from 'react'

import { CopyLinkButton } from '@/components/shared/components/CopyLinkButton'
import {
  DisclosurePanel,
  type DisclosurePanelProps,
} from '@/components/shared/components/DisclosurePanel'
import { cn } from '@/components/shared/utils/css-utils'

import type { HandoutEnvironmentType } from './handout-content-types'

/**
 * The colours of a card's left edge and of its title.
 */
type CardPaletteEntry = {
  /** The left edge. */
  border: string
  /** The title. */
  title: string
}

/**
 * The card colours of each kind of environment.
 */
const CARD_PALETTE: Record<HandoutEnvironmentType, CardPaletteEntry> = {
  theorem: { border: 'border-theorem', title: 'text-theorem-light' },
  exercise: { border: 'border-exercise', title: 'text-exercise-light' },
  example: { border: 'border-example', title: 'text-example-light' },
  problem: { border: 'border-problem', title: 'text-problem-light' },
  definition: { border: 'border-definition', title: 'text-definition-light' },
}

/**
 * Props for the {@link CollapsibleCard} component.
 */
type CollapsibleCardProps = {
  /** Mathematical environment type, determines the color scheme. */
  type: HandoutEnvironmentType
  /** Heading label (e.g., "Theorem 1", "Exercise 3"). */
  title: React.ReactNode
  /** Optional name the author gave the environment (e.g. "Cauchy–Schwarz"). */
  subtitle?: React.ReactNode
  /** Body content of the environment (rendered math blocks, text, images). */
  children: React.ReactNode
  /** Collapsible panels (proof / solution / hints) shown after the body. */
  disclosures?: DisclosurePanelProps[]
  /** Unique anchor ID for deep linking (e.g., "theorem-1"). */
  id: string
  /** Optional control shown in the header's trailing corner. */
  headerAction?: React.ReactNode
}

/**
 * A colored, collapsible card for mathematical environments (theorems, exercises, examples, problems).
 */
export function CollapsibleCard({
  type,
  title,
  subtitle,
  children,
  disclosures,
  id,
  headerAction,
}: CollapsibleCardProps) {
  // Resolve the color scheme for this environment type
  const card = CARD_PALETTE[type]

  return (
    <section id={id} className={cn('bg-card border-l-4 rounded-r-lg my-6 group', card.border)}>
      <div className="p-5 sm:p-6">
        {/* Header. The control floats out of normal flow, so a heading too long to sit beside it
            wraps beneath and reclaims the card's full width. No breakpoint can stand in for the
            float here: where the heading gives way depends on how long the author's subtitle runs,
            not on how wide the card is. */}
        {(title || subtitle || id) && (
          <div className="mb-2 flow-root">
            {/* The card's control, held in the UI typeface so it doesn't inherit its prose serif */}
            {headerAction && <div className="float-right ml-3 ui-text">{headerAction}</div>}
            {/* Label and the author's name for the environment, run together as one phrase, the
                way the printed handout sets it */}
            <span className={cn('ui-text tabular-nums leading-snug', card.title)}>
              {title && (
                <span
                  className={cn(
                    'font-semibold text-[1.06em] sm:text-[1.1em]',
                    // The label is always on the first line, so the leading that matches the
                    // tallest control belongs here and a name wrapped below keeps its own
                    headerAction ? 'leading-9' : 'leading-7',
                    // Keeps the link on the label's line
                    !subtitle && 'whitespace-nowrap'
                  )}
                >
                  {title}
                  {/* The link to the card, for a card with no name to follow */}
                  {!subtitle && (
                    <CopyLinkButton slug={id} iconSize={16} className="ml-1 align-middle" />
                  )}
                </span>
              )}
              {/* An atomic box, so a name that doesn't fit beside the control drops whole to the
                  next line and breaks only once it has that line to itself */}
              {subtitle && (
                <>
                  {' '}
                  <span className="inline-block max-w-full pr-8 text-[0.95em] sm:text-[1em]">
                    ({subtitle})
                    {/* The link to the card, hanging in the room kept on the right, so it never wraps
                        onto a line of its own */}
                    <CopyLinkButton slug={id} iconSize={16} className="-mr-8 ml-1 align-middle" />
                  </span>
                </>
              )}
            </span>
          </div>
        )}
        {/* Card body content */}
        <div className="text-muted-foreground leading-relaxed">
          {children}
          {disclosures && disclosures.length > 0 && (
            <div className="mt-3 rounded-xl border border-hairline divide-y divide-hairline overflow-hidden">
              {disclosures.map((disclosure, index) => (
                <DisclosurePanel key={index} {...disclosure} />
              ))}
            </div>
          )}
        </div>
      </div>
    </section>
  )
}
