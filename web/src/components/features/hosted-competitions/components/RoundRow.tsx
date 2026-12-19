'use client'

import { ChevronRight } from 'lucide-react'
import { useLocale, useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { cn } from '@/components/shared/utils/css-utils'
import type { Locale } from '@/i18n/i18n'

import { useEntryWindowLabel } from '../hooks/use-entry-window-label'
import type { HostedCompetitionGroup } from '../model/hosted-competition-types'

/**
 * Props for the {@link RoundRow} component.
 */
type RoundRowProps = {
  /** The round. */
  group: HostedCompetitionGroup
  /** Where it stands, or null where there is nothing to say. */
  status: ReactNode
  /** Whether the round is open under the row. */
  isOpen: boolean
  /** Opens or folds the round under the row. */
  onToggle: () => void
}

/**
 * One round as a single row of the rounds list: its name, and its window at the row's edge, with where it
 * stands, where there is anything to say, just before the window or, on a phone, under it. On a phone an open
 * round's status leaves the row for the line under it, which the round's card fills.
 */
export function RoundRow({ group, status, isOpen, onToggle }: RoundRowProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // The language the round is named in
  const locale = useLocale() as Locale

  // Wording for the window
  const entryWindowLabel = useEntryWindowLabel()

  // The window it takes entries in
  const entryWindow = entryWindowLabel(group.opensAt, group.closesAt)

  // The row's parts
  const content = (
    <>
      {/* The name, after the chevron that says whether the round is open. The row's padding, the chevron and
          the gap after it add up to 2.125rem, where the card's lines start */}
      <span className="flex min-w-0 items-baseline gap-2">
        <ChevronRight
          aria-hidden
          className={cn(
            'mt-[3px] size-3.5 shrink-0 self-start text-muted transition group-hover:text-foreground motion-reduce:transition-none',
            isOpen && 'rotate-90'
          )}
        />
        <span className="font-medium text-balance text-foreground">{group.name[locale]}</span>
      </span>

      {/* Its window, at the row's edge, breaking after the dash where a narrow phone has no room */}
      <span className="col-start-2 row-start-1 justify-self-end text-right tabular-nums text-muted sm:col-start-3">
        {entryWindow !== null && (
          <>
            <span className="sr-only">{t('entryWindowLabel')}</span>{' '}
            <span className="whitespace-nowrap">{entryWindow.opens} –</span>{' '}
            <span className="whitespace-nowrap">{entryWindow.closes}</span>
          </>
        )}
      </span>

      {/* Where it stands: under the window on a phone, unless the round is open, and before it on a wider
          screen */}
      <span
        className={cn(
          'col-start-2 row-start-2 justify-self-end text-right whitespace-nowrap empty:hidden sm:row-start-1',
          isOpen && 'max-sm:hidden'
        )}
      >
        {status}
      </span>
    </>
  )

  // The row's shape: the name and the window, with where it stands under the window on a phone, or before it
  // on a wider screen. On a phone the window takes at most half the row and breaks after its dash, and the
  // row has the padding a thumb needs; a wider screen's row is a line's. An open row's foot is as tall as the gap
  // between a phone row's lines, so the card's terms line starts where the status stood and the status holds
  // its place when the round opens
  const rowClass = cn(
    'grid w-full grid-cols-[minmax(0,1fr)_fit-content(50%)] items-baseline gap-x-4 gap-y-1.5 rounded-lg px-3 pt-3 text-left text-sm',
    'sm:grid-cols-[minmax(0,1fr)_auto_auto] sm:pt-2.5',
    isOpen ? 'pb-1.5' : 'pb-3 sm:pb-2.5'
  )

  // The row opens and folds its round, lit whole on a hover while folded, and by its chevron alone once open,
  // where the rest of its card would sit outside the light. Its focus ring is drawn inside it, since the frame
  // round it clips what sits past its edge
  return (
    <button
      type="button"
      onClick={onToggle}
      aria-expanded={isOpen}
      className={cn(
        rowClass,
        'group transition-colors focus-ring-inset',
        !isOpen && 'hover:bg-hover'
      )}
    >
      {content}
    </button>
  )
}
