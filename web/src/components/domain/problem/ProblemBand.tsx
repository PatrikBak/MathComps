'use client'

import { ChevronDown, ChevronUp } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useState } from 'react'

import { RichMathEditorRenderer } from '@/components/shared/components/rich-math-editor/components/RichMathEditorRenderer'
import { ScrollRegion } from '@/components/shared/components/ScrollRegion'
import { assertNever } from '@/components/shared/utils/assert-never'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * How much of the surface the statement may take before it scrolls.
 */
type ProblemBandHeight =
  /** Something under the statement wants the same room, so the statement is held to a share of it. */
  | 'shared'
  /** The statement is the only thing on the surface wanting height, so it stands at its own. */
  | 'own'

/**
 * Props for the {@link ProblemBand}.
 */
type ProblemBandProps = {
  /** The problem statement as markdown/math source. */
  statement: string
  /** The room the surface can spare the statement. */
  height: ProblemBandHeight
}

/**
 * The problem statement at the head of a surface, at its own height up to whatever the surface can spare.
 * A longer statement scrolls, so what sits under it gets the same room whatever the problem.
 *
 * Folded, the statement leaves one row that unfolds it. Open, the same control sits in a gutter beside the
 * statement. It stays one control, so folding and unfolding keeps the keyboard focus where it was.
 */
export function ProblemBand({ statement, height }: ProblemBandProps) {
  // Shared content copy
  const tContent = useTranslations('ui.content')

  // Whether the statement is showing
  const [isOpen, setIsOpen] = useState(true)

  return (
    <div className="relative shrink-0 border-b border-hairline">
      {/* The statement, scrolling once it outgrows what the surface can spare it */}
      {isOpen && (
        <StatementFrame height={height}>
          <div className="math-typography math-reference">
            <RichMathEditorRenderer content={statement} imageContext="problems" />
          </div>
        </StatementFrame>
      )}

      {/* The fold toggle */}
      <button
        type="button"
        onClick={() => setIsOpen(!isOpen)}
        aria-expanded={isOpen}
        aria-label={isOpen ? tContent('statement') : undefined}
        className={cn(
          'flex items-center gap-1.5 text-faint hover:text-foreground',
          isOpen
            ? 'absolute right-2 top-1.5 size-6 justify-center sm:right-3'
            : 'w-full px-4 py-1.5 text-xs font-semibold text-muted sm:px-5'
        )}
      >
        {isOpen ? <ChevronUp size={14} /> : <ChevronDown className="size-3.5" />}
        {!isOpen && tContent('statement')}
      </button>
    </div>
  )
}

/**
 * Props for the {@link StatementFrame} component.
 */
type StatementFrameProps = {
  /** The room the surface can spare the statement. */
  height: ProblemBandHeight
  /** The statement. */
  children: React.ReactNode
}

/**
 * The box holding the statement. Held to a share of the surface, it is a {@link ScrollRegion}, so a statement too
 * long for it scrolls from the keyboard too. At its own height it never scrolls down, so it takes no keyboard stop.
 * It still scrolls sideways, since an inline formula never wraps and a long one can be wider than a phone.
 */
function StatementFrame({ height, children }: StatementFrameProps) {
  // Shared content copy
  const tContent = useTranslations('ui.content')

  // The statement's box: a scrollbar that stays on screen, and padding whose right side clears the fold toggle
  const box = 'scrollbar-visible py-2.5 pr-10 pl-4 sm:pl-5'

  // How much room the statement has
  switch (height) {
    // A share of the surface, which a longer statement outgrows
    case 'shared':
      return (
        <ScrollRegion label={tContent('statement')} className={cn('max-h-[18dvh]', box)}>
          {children}
        </ScrollRegion>
      )

    // As much as it needs, so only a formula too wide for it scrolls
    case 'own':
      return <div className={cn('overflow-x-auto overscroll-contain', box)}>{children}</div>

    // Every height is handled above
    default:
      return assertNever(height)
  }
}
