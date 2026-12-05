'use client'

import { MoreVertical } from 'lucide-react'
import { useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import {
  Popover,
  PopoverContent,
  PopoverItem,
  PopoverTrigger,
} from '@/components/shared/components/Popover'
import { keepEscapeInTextField } from '@/components/shared/utils/event-utils'

import { type CardMenuView, useCardMenuView } from '../hooks/use-card-menu-view'
import { ProblemCardActionButton } from './ProblemCardActionButton'
import { UserListMenuItems } from './UserListMenuItems'

/**
 * An action of a problem's card, as the overflow menu lists it once the card's header has no room for it.
 */
export type CardMenuAction = {
  /** Identifies the action among the card's. */
  key: string
  /** The action's icon. */
  icon: ReactNode
  /** What the action is called. */
  label: string
  /** How many of what the action counts there are, null for an action counting nothing. */
  count: number | null
  /**
   * Does the action, handed a function swapping the menu's rows for the reader's lists. The menu closes on the pick
   * unless the action calls that function.
   */
  onSelect: (showLists: () => void) => void
}

/**
 * The props of {@link ProblemCardOverflowMenu}.
 */
type ProblemCardOverflowMenuProps = {
  /** The actions the card's header has no room for, in the header's own order. */
  actions: CardMenuAction[]
  /** The slug of the problem the card shows. */
  problemSlug: string
  /** Opens the list manager. */
  onManageLists: () => void
}

/**
 * The overflow menu of a problem's card, holding the actions its header has no room for. The action putting the
 * problem on a list swaps the rows for the reader's lists in place.
 */
export function ProblemCardOverflowMenu({
  actions,
  problemSlug,
  onManageLists,
}: ProblemCardOverflowMenuProps) {
  // Problems library translations
  const tProblems = useTranslations('problems')

  // The rows the open menu shows, its panel, and the functions changing them
  const { view, panelRef, setOpen, showLists } = useCardMenuView()

  // A function which opens the list manager
  const handleManage = () => {
    // The menu goes first, so it isn't left behind the manager
    setOpen(false)

    // The list manager, opened
    onManageLists()
  }

  // The rows of each view
  const rowsByView: Record<CardMenuView, ReactNode> = {
    actions: actions.map((action) => (
      <PopoverItem
        key={action.key}
        onClick={() => {
          // The menu shuts
          setOpen(false)

          // The action runs, which may open the menu again on the lists
          action.onSelect(showLists)
        }}
      >
        <div className="flex w-full items-center gap-2">
          {action.icon}
          <span className="flex-1">{action.label}</span>
          {action.count !== null && action.count > 0 && (
            <span className="text-xs tabular-nums text-muted">{action.count}</span>
          )}
        </div>
      </PopoverItem>
    )),
    lists: (
      <UserListMenuItems mode="membership" problemSlug={problemSlug} onManage={handleManage} />
    ),
  }

  return (
    <Popover open={view !== null} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <ProblemCardActionButton title={tProblems('moreActions')}>
          <MoreVertical />
        </ProblemCardActionButton>
      </PopoverTrigger>

      <PopoverContent
        ref={panelRef}
        align="end"
        className="min-w-48 !animate-none"
        onEscapeKeyDown={keepEscapeInTextField}
      >
        {view !== null && rowsByView[view]}
      </PopoverContent>
    </Popover>
  )
}
