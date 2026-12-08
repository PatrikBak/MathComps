'use client'

import type { LucideIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import type { ReactElement } from 'react'

import {
  type ButtonElementProps,
  type LinkElementProps,
  LinkOrButton,
} from '@/components/shared/components/LinkOrButton'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * How many things a row under a problem leads to.
 */
type ProblemRowCount = {
  /** The number of things the row leads to. */
  value: number
  /** Whether some of those things are new to the reader. */
  hasNews?: boolean
}

/**
 * Props for the {@link ProblemRowLabel} component.
 */
type ProblemRowLabelProps = {
  /** What the row is called. */
  label: string
  /** The mark on the row, saying what kind of row it is. */
  icon: LucideIcon
  /** How many things the row leads to, said once there are any; null where the row counts nothing. */
  count: ProblemRowCount | null
}

/**
 * Props every {@link ProblemRow} takes, a link or a button: what it says, and whether what it opens is showing.
 */
type ProblemRowOwnProps = ProblemRowLabelProps & {
  /** Whether what the row opens is showing, which keeps the row filled the way the pointer fills it. */
  active?: boolean
}

/**
 * Props of a {@link ProblemRow} with somewhere to go: anything a link takes but its content and classes, which the
 * row draws itself.
 */
type ProblemRowLinkProps = ProblemRowOwnProps & Omit<LinkElementProps, 'children' | 'className'>

/**
 * Props of a {@link ProblemRow} that acts on the page: anything a button takes but its content and classes, which
 * the row draws itself.
 */
type ProblemRowButtonProps = ProblemRowOwnProps & Omit<ButtonElementProps, 'children' | 'className'>

/**
 * Props for the {@link ProblemRow} component, a link's or a button's.
 */
type ProblemRowProps = ProblemRowLinkProps | ProblemRowButtonProps

/**
 * A row under a problem leading somewhere, saying what it opens.
 */
export function ProblemRow(props: ProblemRowLinkProps): ReactElement
/**
 * A row under a problem acting on the page, saying what it opens.
 */
export function ProblemRow(props: ProblemRowButtonProps): ReactElement
export function ProblemRow({ label, icon, count, active = false, ...element }: ProblemRowProps) {
  // The row's look, filled while what it opens is showing
  const className = cn(
    'flex items-center gap-3 rounded-lg px-3 py-2 text-left text-sm',
    active ? 'bg-wash-strong' : 'hover:bg-hover'
  )

  // Somewhere to go: a link
  if ('href' in element) {
    return (
      <LinkOrButton {...element} className={className}>
        <ProblemRowLabel label={label} icon={icon} count={count} />
      </LinkOrButton>
    )
  }

  // Acting on the page: a button
  return (
    <LinkOrButton {...element} className={className}>
      <ProblemRowLabel label={label} icon={icon} count={count} />
    </LinkOrButton>
  )
}

/**
 * What a row under a problem says: its mark, its name, and how many things it leads to. While some of them are new to
 * the reader, the count is filled in and says so to a screen reader.
 */
function ProblemRowLabel({ label, icon: Icon, count }: ProblemRowLabelProps) {
  // Content copy
  const tContent = useTranslations('ui.content')

  return (
    <span className="inline-flex items-center gap-2 text-foreground">
      {/* Mark */}
      <Icon size={15} className="text-muted" />
      {/* Name */}
      {label}
      {/* A space between the name and the count, so the row's accessible name reads them apart */}{' '}
      {/* Count, once there is anything to count */}
      {count !== null && count.value > 0 && (
        <span
          className={cn(
            'rounded-full px-1.5 text-xs font-semibold tabular-nums',
            count.hasNews
              ? 'bg-brand/fill-strong text-brand-foreground'
              : 'bg-brand/tint text-brand-light'
          )}
        >
          {count.value}
          {count.hasNews && <span className="sr-only">{tContent('includingNew')}</span>}
        </span>
      )}
    </span>
  )
}
