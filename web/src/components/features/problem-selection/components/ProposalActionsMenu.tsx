'use client'

import { useDisclosure } from '@mantine/hooks'
import { Bot, MoreVertical } from 'lucide-react'
import { useFormatter, useTranslations } from 'next-intl'
import { useId } from 'react'

import { DefenseChatModal } from '@/components/features/defense/components/DefenseChatModal'
import { MathildaWordmark } from '@/components/features/defense/components/MathildaWordmark'
import { Button } from '@/components/shared/components/Button'
import { ConfirmDialog } from '@/components/shared/components/ConfirmDialog'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/shared/components/DropdownMenu'
import { assertNever } from '@/components/shared/utils/assert-never'
import { dataAttribute } from '@/components/shared/utils/dom-utils'
import { MATHILDA_NAME } from '@/constants/mathilda'
import { useMinWidth } from '@/hooks/use-breakpoint'

import { useAspectNames } from '../hooks/use-aspect-names'
import { useOwnRating } from '../hooks/use-own-rating'
import { useProposalDefenseProblem } from '../hooks/use-proposal-defense-problem'
import { useProposalDeleteConfirmation } from '../hooks/use-proposal-delete-confirmation'
import { useRecommendCategory, useRecommendPaper, useSetAside } from '../hooks/use-proposal-writes'
import { useRecommendationTargetName } from '../hooks/use-recommendation-target-name'
import { aspectKey, headedAspects, type RatingAspect, scoreOn } from '../model/rating-aspects'
import {
  type RecommendationTarget,
  recommendationTargetsOf,
  recommendedKeysOf,
  targetKeyOf,
} from '../model/recommendation-targets'
import { canPlaceOn } from '../model/selection-state'
import type { Proposal } from '../model/selection-types'
import { ScoreBar } from './ScoreBar'
import { useLoadedSelection, useSelectionWorkspace } from './SelectionWorkspaceProvider'
import { SlotGrid } from './SlotGrid'

/** Marks the button opening a problem's menu of actions, by the problem's id. */
export const ACTIONS_MENU_ATTRIBUTE = dataAttribute('data-proposal-actions')

/**
 * Props for the {@link ProposalActionsMenu} component.
 */
type ProposalActionsMenuProps = {
  /** The problem the actions act on. */
  proposal: Proposal
  /** Runs as the delete fires, once the reader confirms it. */
  onDeleted?: () => void
}

/**
 * The rarer things done to a problem: changing what it is recommended for, rating it, setting it aside, bringing it
 * back, deleting it. What it is recommended for is the categories and each draft's paper with no category, which is
 * its own category. On a phone, where the card has no room for them beside its name, the menu also opens the
 * conversation with Mathilda and puts the problem onto the draft on screen while no slot waits for one. Only a lead of
 * some category changes what a problem is recommended for, sets it aside or deletes it, and any lead may, whichever
 * category they lead. Everyone else is offered the rating alone. A problem a round has taken sits in no pool view and
 * can't be deleted, so a lead is offered what it is recommended for and the rating alone.
 */
export function ProposalActionsMenu({ proposal, onDeleted }: ProposalActionsMenuProps) {
  // Actions-menu copy
  const t = useTranslations('problemSelection.actions')

  // The shared names for doing things to something
  const tActions = useTranslations('ui.actions')

  // Recommending the problem for one category, or taking it back
  const recommendCategory = useRecommendCategory()

  // Recommending the problem for one paper with no category, or taking it back
  const recommendPaper = useRecommendPaper()

  // A function which recommends the problem for a target, or takes the recommendation back, through the write the
  // target's kind takes
  const recommend = (target: RecommendationTarget, isRecommended: boolean) => {
    // By the kind of target
    switch (target.kind) {
      case 'category':
        return recommendCategory.mutate({
          proposalId: proposal.id,
          category: target.category.name,
          isRecommended,
        })
      case 'paper':
        return recommendPaper.mutate({
          proposalId: proposal.id,
          paperId: target.paper.id,
          isRecommended,
        })

      // Every kind is handled above
      default:
        return assertNever(target)
    }
  }

  // Setting the problem aside, or bringing it back
  const setAside = useSetAside()

  // Deleting the problem, behind a question
  const deletion = useProposalDeleteConfirmation(proposal, onDeleted)

  // Whether a write changing the slots is still out, which would drop a delete made meanwhile, and the slot waiting
  // for a problem
  const { isChangingSlots, waitingSlot } = useSelectionWorkspace()

  // Lists in the reader's language
  const format = useFormatter()

  // The selection's categories in the order they run, the ones the reader leads, its boards, and the draft on screen
  const { categories, leadCategories, boards, activeBoard } = useLoadedSelection()

  // What the problem can be recommended for, in the order it runs
  const targets = recommendationTargetsOf(categories, boards)

  // The keys of what the problem is recommended for
  const recommended = recommendedKeysOf(proposal)

  // Whether the reader leads any category, whatever the problem is recommended for
  const isLead = leadCategories.length > 0

  // What each recommendation target is called
  const targetName = useRecommendationTargetName()

  // The id of the label naming the targets' rows
  const recommendedId = useId()

  // Whether the screen is a phone's, where the card's own buttons for Mathilda and for placing move in here
  const isPhone = !useMinWidth('sm')

  // What Mathilda would talk about, if anything
  const defenseProblem = useProposalDefenseProblem(proposal)

  // Whether the conversation with Mathilda opened from the menu is open, and the ways to open and close it
  const [isChatOpen, chat] = useDisclosure(false)

  // Whether the grid puts the problem onto the draft on screen, which the card's Put in does instead while a slot
  // waits
  const isPlaceable =
    waitingSlot === null &&
    activeBoard !== null &&
    canPlaceOn(activeBoard, proposal, leadCategories)

  // The id of the label naming the slots' grid
  const placeId = useId()

  // Placing copy
  const tPlace = useTranslations('problemSelection.place')

  return (
    <>
      {/* The menu, not modal: a modal one keeps the page hidden from screen readers after the delete question */}
      <DropdownMenu modal={false}>
        <DropdownMenuTrigger asChild>
          <Button
            size="icon"
            variant="ghost"
            shape="pill"
            aria-label={t('moreFor', { number: proposal.number })}
            // Found by the problem's id, to take the focus once a placement into the waiting slot on a phone takes the
            // Put in button away
            {...ACTIONS_MENU_ATTRIBUTE.stamp(proposal.id)}
          >
            <MoreVertical size={16} />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end" className="min-w-48">
          {/* On a phone, the card's own buttons: Mathilda, and the slots of the draft on screen */}
          {isPhone && (defenseProblem !== null || isPlaceable) && (
            <>
              {defenseProblem !== null && (
                <DropdownMenuItem
                  // Named as one word, which the wordmark's two colours split in two
                  aria-label={MATHILDA_NAME}
                  textValue={MATHILDA_NAME}
                  className="gap-2"
                  onSelect={chat.open}
                >
                  <Bot size={16} strokeWidth={1.75} />
                  <span>
                    <MathildaWordmark />
                  </span>
                </DropdownMenuItem>
              )}
              {isPlaceable && (
                <DropdownMenuGroup aria-labelledby={placeId}>
                  <p id={placeId} className="px-2 pt-1.5 pb-1 text-xs font-semibold text-muted">
                    {tPlace('label')}
                  </p>
                  <div className="px-2 pb-1.5">
                    <SlotGrid proposal={proposal} board={activeBoard} />
                  </div>
                </DropdownMenuGroup>
              )}
              <DropdownMenuSeparator />
            </>
          )}

          {/* What the problem is recommended for, each target switched on its own and the menu kept open, for a
              lead where there are any */}
          {isLead && targets.length > 0 && (
            <>
              <DropdownMenuGroup aria-labelledby={recommendedId}>
                <p id={recommendedId} className="px-2 pt-1.5 pb-1 text-xs font-semibold text-muted">
                  {t('recommendedFor')}
                </p>
                {targets.map((target) => (
                  <DropdownMenuCheckboxItem
                    key={targetKeyOf(target)}
                    checked={recommended.includes(targetKeyOf(target))}
                    onSelect={(event) => event.preventDefault()}
                    onCheckedChange={(isChecked) => recommend(target, isChecked)}
                  >
                    {targetName(target)}
                  </DropdownMenuCheckboxItem>
                ))}
              </DropdownMenuGroup>
              <DropdownMenuSeparator />
            </>
          )}

          {/* The reader's own rating */}
          <RatingRows proposal={proposal} />

          {/* Setting the problem aside or bringing it back, and deleting it, for a lead while no round has
              taken it */}
          {isLead && !proposal.isUsed && (
            <>
              <DropdownMenuSeparator />
              <DropdownMenuItem
                onSelect={() =>
                  setAside.mutate({ proposalId: proposal.id, isSetAside: !proposal.isSetAside })
                }
              >
                {proposal.isSetAside ? t('bringBack') : t('setAside')}
              </DropdownMenuItem>
              <DropdownMenuSeparator />
              <DropdownMenuItem variant="danger" disabled={isChangingSlots} onSelect={deletion.ask}>
                {tActions('delete')}
              </DropdownMenuItem>
            </>
          )}
        </DropdownMenuContent>
      </DropdownMenu>

      {/* The conversation with Mathilda, opened from the menu on a phone */}
      {defenseProblem !== null && (
        <DefenseChatModal problem={defenseProblem} isOpen={isChatOpen} onClose={chat.close} />
      )}

      {/* The question before a delete */}
      <ConfirmDialog
        isOpen={deletion.isConfirming}
        onClose={deletion.dismiss}
        onConfirm={deletion.confirm}
        title={t('deleteTitle', { number: proposal.number })}
        message={
          deletion.attached.length === 0
            ? t('deleteMessage')
            : t('deleteMessageWithAttached', { attached: format.list(deletion.attached) })
        }
        confirmText={tActions('delete')}
        variant="danger"
      />
    </>
  )
}

/**
 * Props for the {@link RatingRows} component.
 */
type RatingRowsProps = {
  /** The problem rated. */
  proposal: Proposal
}

/**
 * The reader's own rating of a problem, a bar of scores per aspect, named as {@link useAspectNames} names them.
 */
function RatingRows({ proposal }: RatingRowsProps) {
  // Rating copy
  const t = useTranslations('problemSelection.ratings')

  // Every aspect the selection rates
  const { ratingAspects } = useLoadedSelection()

  // Each aspect's names
  const { namesOf } = useAspectNames(ratingAspects)

  // The aspects headed on their own, and the difficulties headed together
  const { standalone, grouped } = headedAspects(ratingAspects)

  // The reader's scores and the ways to set them
  const rating = useOwnRating(proposal)

  // The id of the heading over the difficulties
  const difficultiesId = useId()

  // A function which draws one aspect's bar, under the difficulties' heading or on its own
  const barOf = (aspect: RatingAspect, isUnderHeading: boolean) => (
    <ScoreBar
      key={aspectKey(aspect)}
      names={namesOf(aspect)}
      top={aspect.top}
      isUnderHeading={isUnderHeading}
      score={scoreOn(rating.scores, aspect)}
      onScore={(score) => rating.setScore(aspect, score)}
      onKeyScore={(score) => rating.setKeyScore(aspect, score)}
    />
  )

  // The bars of the aspects headed on their own
  const standaloneBars = standalone.map((aspect) => barOf(aspect, false))

  // Every bar on its own, while no difficulties are headed together
  if (grouped.length === 0) return standaloneBars

  // The beauty's bar, then the difficulties' under their heading
  return (
    <>
      {standaloneBars}
      <DropdownMenuGroup aria-labelledby={difficultiesId}>
        <p id={difficultiesId} className="px-2 pt-1.5 text-xs font-semibold text-muted">
          {t('difficulty')}
        </p>
        {grouped.map((aspect) => barOf(aspect, true))}
      </DropdownMenuGroup>
    </>
  )
}
