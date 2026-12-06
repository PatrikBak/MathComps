import type { ReactNode } from 'react'

import { SurfacePanel } from '@/components/shared/components/SurfacePanel'
import { cn } from '@/components/shared/utils/css-utils'

import type { ProblemCardView } from '../types/problem-card-types'

/** The card's padding in each view: a compact card is tighter inside. */
const PADDING_CLASS = {
  full: 'px-4 py-3.5 sm:px-5 sm:py-4',
  compact: 'px-4 py-3 sm:px-5',
} satisfies Record<ProblemCardView, string>

/** The room between the card's header and its statement in each view. */
const STATEMENT_GAP_CLASS = {
  full: 'mt-3',
  compact: 'mt-2',
} satisfies Record<ProblemCardView, string>

/** The room under the card, before the next one, in each view: a compact card stands closer to the next. */
const SPACING_BELOW_CLASS = {
  full: 'pb-4',
  compact: 'pb-2',
} satisfies Record<ProblemCardView, string>

/**
 * Props for the {@link ProblemCardFrame} component.
 */
type ProblemCardFrameProps = {
  /** How the card is drawn. */
  view: ProblemCardView
  /** The rendered element type. */
  as?: 'div' | 'article'
  /** Extra classes. */
  className?: string
  /** The card's content. */
  children: ReactNode
}

/**
 * The panel of a problem's card, padded for its view.
 */
export function ProblemCardFrame({ view, as, className, children }: ProblemCardFrameProps) {
  // The panel, padded for the view
  return (
    <SurfacePanel as={as} radius="xl" className={cn(PADDING_CLASS[view], className)}>
      {children}
    </SurfacePanel>
  )
}

/**
 * Props for the {@link ProblemCardStatement} component.
 */
type ProblemCardStatementProps = {
  /** How the card is drawn. */
  view: ProblemCardView
  /** Extra classes. */
  className?: string
  /** The statement, or the lines standing in for it. */
  children: ReactNode
}

/**
 * The statement's place in a problem's card, set off from the header by the view's gap.
 */
export function ProblemCardStatement({ view, className, children }: ProblemCardStatementProps) {
  // The statement's block, below the header
  return <div className={cn(STATEMENT_GAP_CLASS[view], className)}>{children}</div>
}

/**
 * Props for the {@link ProblemCardSlot} component.
 */
type ProblemCardSlotProps = {
  /** How the card is drawn. */
  view: ProblemCardView
  /** Extra classes. */
  className?: string
  /** The card. */
  children: ReactNode
}

/**
 * A problem card's place in a list, keeping the view's room below it before the next card.
 */
export function ProblemCardSlot({ view, className, children }: ProblemCardSlotProps) {
  // The card with its room below
  return <div className={cn(SPACING_BELOW_CLASS[view], className)}>{children}</div>
}
