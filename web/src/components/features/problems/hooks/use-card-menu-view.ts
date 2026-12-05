import { type RefObject, useRef, useState } from 'react'
import { flushSync } from 'react-dom'

/**
 * The rows the open overflow menu of a problem's card shows: the actions, or the reader's lists to put the problem on.
 */
export type CardMenuView = 'actions' | 'lists'

/**
 * What the overflow menu of a problem's card shows, and the functions changing it.
 */
type UseCardMenuViewResult = {
  /** The rows the open menu shows, null while the menu is shut. */
  view: CardMenuView | null
  /** The menu's open panel. */
  panelRef: RefObject<HTMLDivElement | null>
  /** Opens the menu on the actions, or shuts it. */
  setOpen: (isOpen: boolean) => void
  /**
   * Swaps the rows for the reader's lists, the first of them taking the focus the pressed row had, or the panel while
   * the lists are still loading.
   */
  showLists: () => void
}

/**
 * Holds which rows the overflow menu of a problem's card shows, and moves the focus into the lists once they take
 * the actions' place, since the row that held it is gone.
 *
 * @returns The rows shown, the panel, and the functions changing them.
 */
export function useCardMenuView(): UseCardMenuViewResult {
  // The rows the open menu shows, null while the menu is shut
  const [view, setView] = useState<CardMenuView | null>(null)

  // The menu's open panel
  const panelRef = useRef<HTMLDivElement>(null)

  // A function which opens the menu on the actions, or shuts it
  const setOpen = (isOpen: boolean) => setView(isOpen ? 'actions' : null)

  // A function which swaps the rows for the reader's lists
  const showLists = () => {
    // The lists on the page at once
    flushSync(() => setView('lists'))

    // The first row taking the focus, none while the lists are still loading
    const firstRow = panelRef.current?.querySelector<HTMLElement>('button:enabled') ?? null

    // Where the focus goes: that row, or the panel while there is none
    const focusTarget = firstRow ?? panelRef.current

    // The focus there
    focusTarget?.focus()
  }

  // The rows shown, the panel, and the functions changing them
  return { view, panelRef, setOpen, showLists }
}
