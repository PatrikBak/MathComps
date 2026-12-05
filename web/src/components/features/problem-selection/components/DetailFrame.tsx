'use client'

import type { ReactNode } from 'react'

import type { TabItem } from '@/components/shared/components/Tabs'
import { cn } from '@/components/shared/utils/css-utils'

import { DETAIL_HEADING_ATTRIBUTE } from '../hooks/use-open-detail'
import { BackLink } from './SelectionLinks'

/**
 * Props for the {@link DetailHeading} component.
 */
type DetailHeadingProps = {
  /** The page's subject. */
  subjectId: string
  /** How the page sets its name, beside what every page's name shares. */
  className?: string
  /** The name. */
  children: ReactNode
}

/**
 * The name of a page open over the pool, which focus moves to as the page opens, so a reader's next Tab goes on
 * from it.
 */
export function DetailHeading({ subjectId, className, children }: DetailHeadingProps) {
  return (
    <h2
      tabIndex={-1}
      {...DETAIL_HEADING_ATTRIBUTE.stamp(subjectId)}
      className={cn(
        'text-lg font-semibold hyphens-none focus:outline-hidden sm:text-xl',
        className
      )}
    >
      {children}
    </h2>
  )
}

/**
 * Props for the {@link DetailMissing} component.
 */
type DetailMissingProps = {
  /** The line saying the subject is not there. */
  message: string
}

/**
 * A page whose subject the selection does not hold: the way back, and a line saying so.
 */
export function DetailMissing({ message }: DetailMissingProps) {
  return (
    <div className="space-y-3">
      <BackLink />
      <p className="text-sm text-muted">{message}</p>
    </div>
  )
}

/**
 * What one tab of a page holds.
 */
export type DetailTabContent<TTab extends string> = Omit<TabItem<TTab>, 'id'>
