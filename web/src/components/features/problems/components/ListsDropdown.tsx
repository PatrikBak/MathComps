'use client'

import { useAuth } from '@clerk/nextjs'
import { useDisclosure } from '@mantine/hooks'
import { ChevronDown, Heart, List, Share2 } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useRef, useState } from 'react'

import type { FloatingPanelSurface } from '@/components/shared/components/DropdownMenu'
import { LIGHT_CONTROL_SURFACE_CLASS } from '@/components/shared/components/facets/components/FacetTrigger'
import { LoadingSpinner } from '@/components/shared/components/LoadingSpinner'
import {
  Popover,
  PopoverContent,
  PopoverItem,
  PopoverTrigger,
} from '@/components/shared/components/Popover'
import { cn } from '@/components/shared/utils/css-utils'
import { keepEscapeInTextField } from '@/components/shared/utils/event-utils'

import { useAuthGatedFilter } from '../hooks/use-auth-gated-filter'
import { useUserLists } from '../hooks/use-user-lists'
import type { SearchFiltersState } from '../types/problem-library-types'
import type { UserListDto } from '../types/user-list-types'
import { ManageListsModal, type ManageListsModalRef } from './ManageListsModal'
import { UserListMenuItems } from './UserListMenuItems'

/**
 * The props of {@link ListsDropdown}.
 */
type ListsDropdownProps = {
  /** The filters currently applied. */
  filters: SearchFiltersState
  /** Applies a change the user made in the dropdown. */
  onFiltersChange: (filters: SearchFiltersState) => void
  /** When filtering by a shared list, the display name of that list. Null otherwise. */
  sharedListName: string | null
  /** Called once the user has settled on a body of problems. */
  onListPicked?: () => void
  /** What the picker's panel opens over, which picks its fill. */
  opensOver: FloatingPanelSurface
}

/**
 * Picks which body of problems the library is showing: everything, the ones the user has
 * liked, or one of their lists.
 *
 * The liked problems need an account, so a signed-out user picking them gets a sign-in prompt
 * that carries the choice, and lands back on it afterwards. The user's lists show once they are
 * signed in.
 */
export function ListsDropdown({
  filters,
  onFiltersChange,
  sharedListName,
  onListPicked,
  opensOver,
}: ListsDropdownProps) {
  // Translations for the filter sidebar
  const t = useTranslations('problems.filters')

  // Whether anybody is signed in
  const { isSignedIn } = useAuth()

  // A function which applies a filter only a signed-in reader may have
  const { applyOrPrompt } = useAuthGatedFilter(onFiltersChange)

  // Whether the list menu's new-list field is open, as the menu last reported it
  const [isCreating, setIsCreating] = useState(false)

  // Whether the dropdown is showing, and the functions opening and closing it. Closing it removes the new-list field
  // without the field reporting that, so each opening starts with no list being named.
  const [isOpen, { open, close }] = useDisclosure(false, { onOpen: () => setIsCreating(false) })

  // A function which opens or closes the dropdown, whichever the popover asks for
  const handleOpenChange = (wantsOpen: boolean) => (wantsOpen ? open() : close())

  // The user's own lists, which only exist once they are signed in
  const { lists, likedCount, isLoading: isListsLoading } = useUserLists()

  // The modal managing the user's lists
  const manageRef = useRef<ManageListsModalRef>(null)

  // A function which puts away the dropdown and whatever holds it, the choice having been made
  const dismissAfterChoice = () => {
    // The dropdown shuts
    close()

    // Whatever holds it hears the choice is made
    onListPicked?.()
  }

  // A function which hands over to the manage-lists modal
  const handleManage = () => {
    // The dropdown goes first, so it isn't left hanging behind the modal
    close()

    // The manage-lists modal, opened
    manageRef.current?.open()
  }

  // What the trigger reads, which for a list holds only once the lists have arrived
  const currentLabel = getCurrentLabel(filters, lists ?? [], sharedListName, t)

  // Whether the list being browsed is one someone shared, not one of the user's own
  const isSharedList =
    !!filters.listContentId && !lists?.some((list) => list.contentId === filters.listContentId)

  // The icon standing for whichever body of problems is showing
  const CurrentIcon = filters.favoritesOnly ? Heart : isSharedList ? Share2 : List

  // A function which goes back to showing the whole library
  const handleSelectAll = () => {
    // The liked filter and the list filter go
    onFiltersChange({ ...filters, favoritesOnly: false, listContentId: null })

    // Nothing is left hanging open behind the choice
    dismissAfterChoice()
  }

  // A function which shows only the problems the user has liked
  const handleSelectLiked = () => {
    // Liking is the user's own, so a signed-out one is asked to sign in and brought back to this
    // same choice. Any list filter gives way to it either way.
    const wasAnswered = applyOrPrompt(
      { ...filters, favoritesOnly: true, listContentId: null },
      t('viewFavoritesAuthReason')
    )

    // Whichever way it went, nothing is left hanging open behind an answered choice
    if (wasAnswered) dismissAfterChoice()
  }

  // A function which shows only the problems on one of the user's lists
  const handleSelectList = (contentId: string) => {
    // The liked filter gives way to the list
    onFiltersChange({ ...filters, favoritesOnly: false, listContentId: contentId })

    // Nothing is left hanging open behind the choice
    dismissAfterChoice()
  }

  // Whether the whole library is showing, with no liked or list filter set
  const isAllActive = !filters.favoritesOnly && !filters.listContentId

  // The trigger can only name a list once the lists have arrived, so until then it waits. The whole library and the
  // liked problems read under fixed names, which need no lists
  const isTriggerLoading = isListsLoading && !!filters.listContentId

  return (
    <>
      {/* Lists dropdown */}
      <Popover open={isOpen} onOpenChange={handleOpenChange}>
        {/* Trigger button */}
        <PopoverTrigger asChild>
          <button
            className={cn(
              'flex w-full items-center justify-between gap-2 rounded-lg border px-3 py-2.5 text-sm font-medium transition-all duration-200',
              'text-foreground focus:outline-none focus-visible:ring-2 focus-visible:ring-focus',
              LIGHT_CONTROL_SURFACE_CLASS
            )}
          >
            <div className="flex items-center gap-2 min-w-0">
              {isTriggerLoading ? (
                <LoadingSpinner className="h-4 w-4" />
              ) : (
                <>
                  <CurrentIcon className="h-4 w-4 shrink-0 text-muted" />
                  <span className="truncate">{currentLabel}</span>
                </>
              )}
            </div>
            <ChevronDown
              className={cn(
                'h-4 w-4 shrink-0 text-muted transition-transform duration-200',
                isOpen && 'rotate-180'
              )}
            />
          </button>
        </PopoverTrigger>

        {/* Popover content */}
        <PopoverContent
          align="start"
          opensOver={opensOver}
          className="w-[var(--radix-popover-trigger-width)]"
          onEscapeKeyDown={keepEscapeInTextField}
        >
          {/* All Problems */}
          <PopoverItem
            disabled={isCreating}
            onClick={handleSelectAll}
            className={cn(isAllActive && 'text-brand-light')}
          >
            <div className="flex w-full items-center gap-2">
              <List className={cn('h-4 w-4', isAllActive ? 'text-brand-light' : 'text-muted')} />
              <span>{t('allProblems')}</span>
            </div>
          </PopoverItem>

          {/* Liked */}
          <PopoverItem
            disabled={isCreating}
            onClick={handleSelectLiked}
            className={cn(filters.favoritesOnly && 'text-brand-light')}
          >
            <div className="flex w-full items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <Heart
                  className={cn(
                    'h-4 w-4',
                    filters.favoritesOnly ? 'text-brand-light' : 'text-muted'
                  )}
                />
                <span>{t('myFavorites')}</span>
              </div>
              {isSignedIn && likedCount !== undefined && (
                <span className="text-xs text-muted">{likedCount}</span>
              )}
            </div>
          </PopoverItem>

          {/* Custom lists and new-list creation */}
          <UserListMenuItems
            mode="filter"
            activeContentId={filters.listContentId}
            onSelectList={handleSelectList}
            onClose={close}
            onManage={handleManage}
            onCreatingChange={setIsCreating}
          />
        </PopoverContent>
      </Popover>

      {/* Manage Lists Modal */}
      <ManageListsModal ref={manageRef} onSelectList={handleSelectList} />
    </>
  )
}

/**
 * Names whatever the library is currently narrowed to.
 *
 * @param filters - The current filter state.
 * @param lists - The user's own lists.
 * @param sharedListName - The name of a list someone shared with the user.
 * @param t - The translation function.
 * @returns The name the trigger reads under.
 */
function getCurrentLabel(
  filters: SearchFiltersState,
  lists: UserListDto[],
  sharedListName: string | null,
  t: ReturnType<typeof useTranslations<'problems.filters'>>
): string {
  // The liked view reads under a fixed name
  if (filters.favoritesOnly) return t('myFavorites')

  // A list narrows the library, and carries its own name
  if (filters.listContentId) {
    // The list among the user's own, if it is one of them
    const ownList = lists.find((list) => list.contentId === filters.listContentId)

    // One of the user's own lists
    if (ownList) return ownList.name

    // A list someone shared, which carries its own name
    if (sharedListName) return sharedListName

    // A list that isn't the user's and has no name to show reads as a shared one
    return t('sharedListLabel')
  }

  // Nothing narrows the library, so it reads as everything
  return t('allProblems')
}
