'use client'

import { useDisclosure } from '@mantine/hooks'
import { useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { Popover, PopoverContent, PopoverTrigger } from '@/components/shared/components/Popover'
import { keepEscapeInTextField } from '@/components/shared/utils/event-utils'

import { useListMenuGate } from '../hooks/use-list-menu-gate'
import { ProblemCardActionButton } from './ProblemCardActionButton'
import { UserListMenuItems } from './UserListMenuItems'

/**
 * Props for {@link AddToListMenu}
 */
type AddToListMenuProps = {
  /** The slug of the problem to manage list membership for */
  problemSlug: string
  /** The button's icon. */
  icon: ReactNode
  /** Opens the list manager. */
  onManageLists: () => void
}

/**
 * A button on a problem's card opening a menu that puts the problem on the reader's lists and takes it off them. A
 * signed-out reader gets a sign-in prompt instead.
 */
export function AddToListMenu({ problemSlug, icon, onManageLists }: AddToListMenuProps) {
  // A function which opens the menu for a signed-in reader only
  const gateListMenu = useListMenuGate()

  // Problems library translations
  const t = useTranslations('problems')

  // Whether the menu is open, and the functions opening and closing it
  const [isOpen, { open, close }] = useDisclosure(false)

  // A function which opens the list manager
  const handleManage = () => {
    // The menu goes first, so it isn't left behind the manager
    close()

    // The list manager, opened
    onManageLists()
  }

  // A function which opens the menu for a signed-in reader only, or closes it
  const handleOpenChange = (wantsOpen: boolean) => (wantsOpen ? gateListMenu(open) : close())

  return (
    <Popover open={isOpen} onOpenChange={handleOpenChange}>
      <PopoverTrigger asChild>
        <ProblemCardActionButton title={t('addToList')}>{icon}</ProblemCardActionButton>
      </PopoverTrigger>

      <PopoverContent
        align="end"
        className="min-w-48 !animate-none"
        onEscapeKeyDown={keepEscapeInTextField}
      >
        <UserListMenuItems mode="membership" problemSlug={problemSlug} onManage={handleManage} />
      </PopoverContent>
    </Popover>
  )
}
