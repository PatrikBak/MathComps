'use client'

import { useCallback } from 'react'

import { paramAddress } from '@/components/shared/utils/url-utils'
import { useAddressedState } from '@/hooks/use-addressed-state'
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

/** The board on screen as the address names it, by id. */
const BOARD_ADDRESS = paramAddress(BOARD_PARAM)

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
 * opens the paper's board. A waiting slot is let go once its board leaves the screen, and once that board is
 * finalized, a finalized board taking no placement. A slot shows as waiting only while the reader leads its paper.
 *
 * @param selection - The selection's boards, its papers by id and the reader's lead categories; null until the
 * selection arrives.
 *
 * @returns The board on screen, the slot waiting on it, and the ways to change both.
 */
export function useBoardPicking(
  selection: Pick<SelectionIndex, 'boards' | 'papersById' | 'leadCategories'> | null
): UseBoardPickingResult {
  // The board kept on screen, by id: the one the address opened on, until a board is shown, picked or stepped to in
  // its place; null while there is none
  const [shownBoardId, setShownBoardId] = useAddressedState({
    address: BOARD_ADDRESS,
    followHistory: boardAfterHistoryStep,
  })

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

  // The board on screen while it still takes placements, by id; null while there is none, or it is finalized
  const draftOnScreenId = activeBoard !== null && isDraft(activeBoard) ? activeBoard.id : null

  // The slot waiting for a problem, let go whenever another board comes on screen or the one on screen is finalized
  const [waitingSlot, setWaitingSlot] = useKeyedState<SlotAddress | null>(draftOnScreenId, null)

  // A function which puts a board on screen
  const selectBoard = useCallback((boardId: string) => setShownBoardId(boardId), [setShownBoardId])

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

/**
 * The board kept on screen after a step back or forward through history.
 *
 * @param named - The board the step's address names, by id; null when it names none.
 * @param shown - The board kept on screen before the step, by id; null when there was none.
 *
 * @returns The board the step names, or the one already on screen when it names none.
 */
function boardAfterHistoryStep(named: string | null, shown: string | null): string | null {
  // The step's board, else the one already on screen
  return named ?? shown
}
