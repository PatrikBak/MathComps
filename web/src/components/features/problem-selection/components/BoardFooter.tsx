'use client'

import { useTranslations } from 'next-intl'
import { useId } from 'react'

import { Button } from '@/components/shared/components/Button'
import { localeCodeList } from '@/i18n/i18n'

import { canFinalize, finalizeBlockers } from '../model/selection-state'
import type { Board } from '../model/selection-types'
import { ProposalLink } from './SelectionLinks'
import { useLoadedSelection, useSelectionWorkspace } from './SelectionWorkspaceProvider'

/**
 * Props for the {@link BoardFooter} component.
 */
type BoardFooterProps = {
  /** The board on screen. */
  board: Board
  /** Opens the finalize dialog. */
  onFinalize: () => void
}

/**
 * A footer holding the press that sends a draft to its cycle's rounds, shown only while {@link canFinalize} holds.
 * Notes above the press say the board is ready, or name each problem a round would still refuse.
 */
export function BoardFooter({ board, onFinalize }: BoardFooterProps) {
  // Board copy
  const t = useTranslations('problemSelection.board')

  // Every proposal by id
  const { proposalsById } = useLoadedSelection()

  // Whether a write changing the slots is still out
  const { isChangingSlots } = useSelectionWorkspace()

  // The id of the notes above the press, which the press takes as its description
  const notesId = useId()

  // Only a finalizable board gets the footer, every other one leaving a bare gap
  if (!canFinalize(board)) return <div className="h-3" />

  // What stops the board going
  const blockers = finalizeBlockers(board, proposalsById)

  // Whether the board can go, with no slot empty and every problem ready
  const isReady = blockers.emptySlots === 0 && blockers.unready.length === 0

  // Whether there are notes above the press: the board ready, or a problem a round would refuse
  const hasNotes = isReady || blockers.unready.length > 0

  return (
    <div className="mt-3 space-y-3 border-t border-foreground/10 px-4 py-3">
      {/* Notes above the press: the board ready, or each problem a round would still refuse */}
      {hasNotes && (
        <ul id={notesId} className="space-y-1.5 text-xs text-muted">
          {isReady && <li>{t('ready')}</li>}
          {blockers.unready.map(({ proposal, languages }) => (
            <li key={proposal.id} className="flex gap-1.5">
              {/* The problem's number, opening it in full */}
              <ProposalLink
                proposalId={proposal.id}
                className="text-link hover:text-link-hover"
                plain
              >
                {`#${proposal.number}`}
              </ProposalLink>

              {/* What the problem still needs */}
              <span>{t('needsLanguages', { languages: localeCodeList(languages) })}</span>
            </li>
          ))}
        </ul>
      )}

      {/* The press opening the finalize dialog, unavailable by its ARIA state alone, so the focus a closing
          dialog hands back to it still lands once a refusal has left the board unable to go */}
      <Button
        variant="primary"
        size="sm"
        fullWidth
        // Capped in width, and centered in a footer wider than the cap
        className="mx-auto flex max-w-sm"
        aria-disabled={!isReady || isChangingSlots}
        aria-describedby={hasNotes ? notesId : undefined}
        onClick={onFinalize}
      >
        {t('finalize')}
      </Button>
    </div>
  )
}
