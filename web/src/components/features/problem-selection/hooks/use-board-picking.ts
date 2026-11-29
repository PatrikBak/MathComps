'use client'

import { useWindowEvent } from '@mantine/hooks'
import { useCallback, useState } from 'react'

import { useAddressSync } from '@/hooks/use-address-sync'
import { useInitialUrlState } from '@/hooks/use-initial-url-state'
import { useKeyedState } from '@/hooks/use-keyed-state'

import { BOARD_PARAM, OPEN_PAPER_PARAM } from '../model/selection-routes'
import {
  isDraft,
  isLeadOf,
  pickActiveBoard,
  sameSlot,
  type SelectionIndex,
} from '../model/selection-state'
import type { Board, SlotAddress } from '../model/selection-types'

/** Every query parameter the board on screen owns. */
const BOARD_PARAMS = [BOARD_PARAM]

/**
 * Return type for {@link useBoardPicking}.
 */
export type UseBoardPickingResult = {
  /** The board on screen; null when there is none. */
  activeBoard: Board | null
  /**
   * The slot the next placement goes into, on the board on screen in a paper the reader leads; null when none
   * is waiting.
   */
  waitingSlot: SlotAddress | null
  /** Puts a board on screen, letting go of a slot waiting on any other. */
  selectBoard: (boardId: string) => void
  /** Makes a slot the one the next placement goes into, or lets it go when it already is. */
  toggleWaiting: (slot: SlotAddress) => void
  /** Lets the waiting slot go. */
  stopWaiting: () => void
}

/**
 * Which board the reader is filling, and which of its slots waits for a problem from the pool. The board on
 * screen stays there until the reader picks another or a step back or forward through history names another.
 * Finalizing it, by this reader or another, or its rounds opening, never puts a different board in its place. The
 * address names the board on screen, so a reload or a shared link opens it. A link naming a paper but no board
 * opens the paper's board. A slot waiting on the board on screen when that board is finalized is let go, a
 * finalized board taking no placement. A slot shows as waiting only while the reader leads its paper.
 *
 * @param selection - The selection's boards, its papers by id and the reader's lead categories; null until the
 * selection arrives.
 *
 * @returns The board on screen, the slot waiting on it, and the ways to change both.
 */
export function useBoardPicking(
  selection: Pick<SelectionIndex, 'boards' | 'papersById' | 'leadCategories'> | null
): UseBoardPickingResult {
  // The board the address named when the page opened
  const addressedBoardId = useInitialUrlState((searchParams) => searchParams.get(BOARD_PARAM))

  // The board kept on screen, by id: the one the address opened on, until a board is shown or picked in its place;
  // null while there is neither
  const [shownBoardId, setShownBoardId] = useState(addressedBoardId)

  // The paper the address named when the page opened
  const addressedPaperId = useInitialUrlState((searchParams) => searchParams.get(OPEN_PAPER_PARAM))

  // The board holding the paper the address opened on, for an address naming no board
  const paperBoardId =
    addressedPaperId === null
      ? null
      : (selection?.papersById.get(addressedPaperId)?.board.id ?? null)

  // The board on screen
  const activeBoard = pickActiveBoard(selection?.boards ?? [], shownBoardId ?? paperBoardId)

  // Whatever board ends up on screen is the one kept there from now on
  if (activeBoard !== null && activeBoard.id !== shownBoardId) setShownBoardId(activeBoard.id)

  // The board kept on screen, as the address names it. Until a board is shown, this is the board the address opened
  // on, so the first query the address sync gets is the one the address already holds, as the sync takes on trust
  const boardQuery =
    shownBoardId === null ? '' : new URLSearchParams({ [BOARD_PARAM]: shownBoardId }).toString()

  // The address naming the board on screen, every other parameter left as it stands
  useAddressSync(boardQuery, BOARD_PARAMS)

  // Whether the board on screen has been finalized
  const isShownBoardFinalized = activeBoard !== null && !isDraft(activeBoard)

  // The slot waiting for a problem, let go whenever the board on screen is finalized under it
  const [waitingSlot, setWaitingSlot] = useKeyedState<SlotAddress | null>(
    isShownBoardFinalized,
    null
  )

  // A function which puts a board on screen
  const selectBoard = useCallback(
    (boardId: string) => {
      // The board picked
      setShownBoardId(boardId)

      // And a slot waiting on any other board let go
      setWaitingSlot((current) =>
        current !== null && current.boardId === boardId ? current : null
      )
    },
    [setWaitingSlot]
  )

  // A function which puts on screen the board the address names, after a step back or forward through history
  const followAddress = useCallback(() => {
    // The board the step's address names
    const boardId = new URLSearchParams(window.location.search).get(BOARD_PARAM)

    // The step's board put on screen, where its address names one
    if (boardId !== null) selectBoard(boardId)
  }, [selectBoard])

  // The address's board after every step back or forward through history
  useWindowEvent('popstate', followAddress)

  // A function which makes a slot the waiting one, or lets it go when it already is
  const toggleWaiting = useCallback(
    (slot: SlotAddress) =>
      setWaitingSlot((current) => (current !== null && sameSlot(current, slot) ? null : slot)),
    [setWaitingSlot]
  )

  // A function which lets the waiting slot go
  const stopWaiting = useCallback(() => setWaitingSlot(null), [setWaitingSlot])

  // The paper of the waiting slot, while the slot sits on the board on screen
  const waitingPaper =
    waitingSlot !== null && waitingSlot.boardId === activeBoard?.id
      ? activeBoard.papers.find((paper) => paper.id === waitingSlot.paperId)
      : undefined

  // The waiting slot, while its paper is one the reader leads
  const waitingOnScreen =
    waitingPaper !== undefined && isLeadOf(selection?.leadCategories ?? [], waitingPaper)
      ? waitingSlot
      : null

  // The board on screen, the slot waiting on it, and the ways to change both
  return { activeBoard, waitingSlot: waitingOnScreen, selectBoard, toggleWaiting, stopWaiting }
}
