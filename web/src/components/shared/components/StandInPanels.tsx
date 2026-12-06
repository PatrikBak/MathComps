import type { ReactNode } from 'react'

import { cn } from '@/components/shared/utils/css-utils'

/**
 * Props for the {@link CompactPanel} component.
 */
type CompactPanelProps = {
  /** Extra classes, such as the text style of what the panel holds. */
  className?: string
  /** What stands in for the missing content. */
  children: ReactNode
}

/**
 * Props for the {@link PagePanel} component.
 */
type PagePanelProps = {
  /** Extra classes, such as the panel's own padding. */
  className?: string
  /** What stands in for the missing content. */
  children: ReactNode
}

/**
 * The dashed panel a stand-in sits in when it has to fit inside a column rather than fill a page.
 */
export function CompactPanel({ className, children }: CompactPanelProps) {
  // The dashed frame around the stand-in, sized for a column
  return (
    <div
      className={cn(
        'flex flex-col items-center gap-2 rounded-lg border border-dashed border-foreground/15 px-4 py-10 text-center',
        className
      )}
    >
      {children}
    </div>
  )
}

/**
 * The dashed panel a stand-in sits in when it fills the space a page's list would.
 */
export function PagePanel({ className, children }: PagePanelProps) {
  // The tall dashed frame around the stand-in
  return (
    <div
      className={cn(
        'flex flex-col items-center justify-center rounded-xl border border-dashed border-foreground/10 bg-surface/30 py-16 text-center',
        className
      )}
    >
      {children}
    </div>
  )
}

/**
 * Props for the {@link NoticePanel} component.
 */
type NoticePanelProps = {
  /** Extra classes, such as the text's color or how the panel fills its column. */
  className?: string
  /** What the notice says, with any way on. */
  children: ReactNode
}

/**
 * The dashed panel a notice sits in, saying why there is nothing to show or do here, centered in whatever room
 * it is given.
 */
export function NoticePanel({ className, children }: NoticePanelProps) {
  // The dashed frame around the notice
  return (
    <div
      className={cn(
        'flex flex-col items-center justify-center gap-3 p-6 text-center text-sm text-muted',
        'rounded-lg border border-dashed border-foreground/10',
        className
      )}
    >
      {children}
    </div>
  )
}
