import type { ReactNode } from 'react'

import { cn } from '@/components/shared/utils/css-utils'

/**
 * Props for the {@link ProblemCardCornerWord} component.
 */
type ProblemCardCornerWordProps = {
  /** Opens what the word stands for. */
  onClick: () => void
  /** The word. */
  children: ReactNode
}

/**
 * A word in muted spaced capitals at the bottom right of a problem's card, opening something about the problem.
 * Several stand in one row, and the last of them ends on the statement's right edge.
 */
export function ProblemCardCornerWord({ onClick, children }: ProblemCardCornerWordProps) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={cn(
        'whitespace-nowrap rounded-sm text-[11px] font-semibold uppercase sm:text-[11.5px]',
        'tracking-[0.14em] text-muted-foreground transition-colors hover:text-foreground',
        // The last word pulled out by the spacing after its last letter, so that letter ends on the statement's
        // right edge
        'last:-mr-[0.14em]'
      )}
    >
      {children}
    </button>
  )
}
