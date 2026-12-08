import { Check, Heart, Link, MessageSquare, MessageSquarePlus, Plus } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { Fragment, type ReactNode, useRef } from 'react'

import { CountBadge } from '@/components/shared/components/CountBadge'
import { cn } from '@/components/shared/utils/css-utils'
import { useFittedRow } from '@/hooks/use-fitted-row'

import { useListMenuGate } from '../hooks/use-list-menu-gate'
import { useProblemPermalink } from '../hooks/use-problem-permalink'
import { useToggleProblemLike } from '../hooks/use-toggle-problem-like'
import { useToggleProblemMark } from '../hooks/use-toggle-problem-mark'
import type { Problem } from '../types/problem-api-types'
import { AddToListMenu } from './AddToListMenu'
import { ManageListsModal, type ManageListsModalRef } from './ManageListsModal'
import { ProblemCardActionButton } from './ProblemCardActionButton'
import { type CardMenuAction, ProblemCardOverflowMenu } from './ProblemCardOverflowMenu'

/**
 * The classes drawing an icon in a row of the overflow menu.
 */
const MENU_ICON_CLASS = 'h-4 w-4 shrink-0'

/**
 * One action of a card, drawn in its header where it has room and in the overflow menu where it hasn't.
 */
type CardAction = CardMenuAction & {
  /** The action as it stands in the header. */
  inHeader: ReactNode
}

/**
 * The props of {@link ProblemCardActions}.
 */
type ProblemCardActionsProps = {
  /** The problem the actions act on. */
  problem: Problem
  /** Opens the problem's comments. */
  onOpenComments: () => void
  /** Shows the problems of one of the reader's lists, by the list's content id. */
  onSelectList: (contentId: string) => void
}

/**
 * What can be done to a problem from its card: marking it as dealt with, liking it, its comments, putting it on a
 * list and copying its link. The ones the header has no room for move into an overflow menu, one at a time from the
 * last.
 */
export function ProblemCardActions({
  problem,
  onOpenComments,
  onSelectList,
}: ProblemCardActionsProps) {
  // Problems library translations
  const tProblems = useTranslations('problems')

  // A function which marks a problem as dealt with, or takes the mark back
  const toggleMark = useToggleProblemMark()

  // A function which likes a problem, or takes the like back
  const toggleLike = useToggleProblemLike()

  // A function which copies a problem's link
  const copyPermalink = useProblemPermalink()

  // A function which opens the lists menu for a signed-in reader only
  const gateListMenu = useListMenuGate()

  // The list manager
  const manageListsRef = useRef<ManageListsModalRef>(null)

  // A function which opens the list manager
  const openListManager = () => manageListsRef.current?.open()

  // A function which marks the card's problem as dealt with, or takes the mark back
  const handleMarkToggle = () => toggleMark(problem.slug)

  // A function which likes the card's problem, or takes the like back
  const handleLikeToggle = () => toggleLike(problem.slug)

  // A function which copies the card's problem's link
  const handleLinkCopy = () => copyPermalink(problem.slug)

  // What the mark is called, by whether the problem carries it
  const markLabel = problem.marked ? tProblems('marks.unmark') : tProblems('marks.mark')

  // What the like is called, by whether the reader likes the problem
  const likeLabel = problem.liked ? tProblems('unlike') : tProblems('like')

  // The mark's colour, by whether the problem carries it
  const markColorClass = problem.marked ? 'text-success-light' : 'text-muted'

  // Whether anybody has commented on the problem
  const hasComments = problem.commentCount > 0

  // The comments' icon, inviting the first comment while there is none
  const CommentsIcon = hasComments ? MessageSquare : MessageSquarePlus

  // The actions in their order in the header, which is the order a narrowing header keeps them in: the least used last
  const actions: CardAction[] = [
    {
      key: 'mark',
      icon: <Check className={cn(MENU_ICON_CLASS, markColorClass)} />,
      label: markLabel,
      count: null,
      onSelect: handleMarkToggle,
      inHeader: (
        <ProblemCardActionButton onClick={handleMarkToggle} title={markLabel}>
          <Check
            className={cn('transition-all duration-500', markColorClass)}
            strokeWidth={problem.marked ? 3 : 2}
          />
        </ProblemCardActionButton>
      ),
    },
    {
      key: 'like',
      // The heart, in the header's tint
      icon: (
        <CountBadge count={0} color="red" isHighlighted={problem.liked}>
          <Heart className={cn(MENU_ICON_CLASS, problem.liked && 'fill-current')} />
        </CountBadge>
      ),
      label: likeLabel,
      count: problem.likeCount,
      onSelect: handleLikeToggle,
      // The heart, its count beside it once anybody has liked the problem
      inHeader: (
        <ProblemCardActionButton
          className={cn(problem.likeCount > 0 && 'pr-1 sm:pr-1.5')}
          onClick={handleLikeToggle}
          title={likeLabel}
        >
          <CountBadge count={problem.likeCount} color="red" isHighlighted={problem.liked}>
            <Heart className={cn('transition-all duration-200', problem.liked && 'fill-current')} />
          </CountBadge>
        </ProblemCardActionButton>
      ),
    },
    {
      key: 'comments',
      // The comments' icon, in the header's tint
      icon: (
        <CountBadge count={0} color="indigo" isHighlighted={hasComments}>
          <CommentsIcon className={MENU_ICON_CLASS} />
        </CountBadge>
      ),
      label: tProblems('commentsButton'),
      count: problem.commentCount,
      onSelect: onOpenComments,
      // The comments' icon, counting them once there are any
      inHeader: (
        <ProblemCardActionButton
          className={cn(hasComments && 'pr-1 sm:pr-1.5')}
          onClick={onOpenComments}
          title={tProblems('commentsButton')}
        >
          <CountBadge count={problem.commentCount} color="indigo" isHighlighted={hasComments}>
            <CommentsIcon />
          </CountBadge>
        </ProblemCardActionButton>
      ),
    },
    {
      key: 'lists',
      icon: <Plus className={cn(MENU_ICON_CLASS, 'text-muted')} />,
      label: tProblems('addToList'),
      count: null,
      onSelect: gateListMenu,
      inHeader: (
        <AddToListMenu problemSlug={problem.slug} icon={<Plus />} onManageLists={openListManager} />
      ),
    },
    {
      key: 'link',
      icon: <Link className={cn(MENU_ICON_CLASS, 'text-muted')} />,
      label: tProblems('share'),
      count: null,
      onSelect: handleLinkCopy,
      inHeader: (
        <ProblemCardActionButton onClick={handleLinkCopy} title={tProblems('share')}>
          <Link />
        </ProblemCardActionButton>
      ),
    },
  ]

  // How many of the actions keep their place in the header, counted from the first, the overflow menu after them
  const { attachRow, visibleCount } = useFittedRow<HTMLDivElement>({
    itemCount: actions.length,
    pinnedCount: 0,
    hasMenu: true,
  })

  // The actions the header has no room for
  const overflowActions = actions.slice(visibleCount)

  return (
    <div
      className={cn(
        // Each action's size and the gap between two, smaller on a phone
        '[--card-action-gap:0rem] [--card-action-size:1.75rem]',
        'sm:[--card-action-gap:0.25rem] sm:[--card-action-size:2.25rem]',
        'ml-auto flex items-center',
        // Never narrower than the overflow menu
        'min-w-(--card-action-size)',
        // Pulled up and in by the buttons' own padding, so the icons line up with the name and the card's edge
        '-my-1 -mr-1 sm:-my-2 sm:-mr-2'
      )}
      // As wide as every action side by side, narrower once the name has taken its room
      style={{
        flexBasis: `calc(${actions.length} * var(--card-action-size) + ${actions.length - 1} * var(--card-action-gap))`,
      }}
    >
      {/* The actions with room in the header, then the overflow menu while any has none, padded so their focus rings
          clear its clipping */}
      <div
        ref={attachRow}
        className={cn(
          '-m-1 flex w-0 min-w-0 flex-1 items-center justify-end gap-(--card-action-gap) overflow-hidden p-1',
          // Every action, and the menu, a square of the actions' size that a narrow row never squeezes
          '*:size-(--card-action-size) *:shrink-0'
        )}
      >
        {actions.slice(0, visibleCount).map((action) => (
          <Fragment key={action.key}>{action.inHeader}</Fragment>
        ))}
        {overflowActions.length > 0 && (
          <ProblemCardOverflowMenu
            actions={overflowActions}
            problemSlug={problem.slug}
            onManageLists={openListManager}
          />
        )}
      </div>

      {/* List manager */}
      <ManageListsModal ref={manageListsRef} onSelectList={onSelectList} />
    </div>
  )
}
