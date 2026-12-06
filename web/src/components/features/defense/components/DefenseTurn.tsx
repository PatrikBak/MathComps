'use client'

import { useReducedMotion } from '@mantine/hooks'
import { Flag, Layers, Mail, StickyNote, Undo2 } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useState } from 'react'

import { Button } from '@/components/shared/components/Button'
import { Eyebrow } from '@/components/shared/components/Eyebrow'
import { RichMathEditorRenderer } from '@/components/shared/components/rich-math-editor/components/RichMathEditorRenderer'
import { cn } from '@/components/shared/utils/css-utils'
import { formatDurationMs } from '@/components/shared/utils/duration-utils'

import { TURN_ID_ATTRIBUTE } from '../hooks/use-reveal-pointed-turn'
import type { Turn } from '../model/defense-types'
import { DefenseTurnPhotos } from './DefenseTurnPhotos'
import { TURN_STYLES } from './turn-styles'

/**
 * A control a turn offers its reader, and what it is called. What pressing it does to the turn is the caller's to
 * say.
 */
export type TurnMark = {
  /** The accessible label for the control. */
  label: string
  /** Acts on the named turn. */
  onMark: (turnId: string) => void
}

/**
 * The way into the drafts a reply went through before it was sent. Only a reader reviewing the
 * conversation gets this: a rejected draft is one a guard sent back, so a turn only offers it
 * where the reader is allowed to see what the student was kept from.
 */
export type TurnDraftsMark = {
  /**
   * The accessible label for the control, given how many drafts it opens. It takes the count because the
   * label is the control's whole accessible name, and the count it shows would otherwise go unannounced.
   */
  label: (draftCount: number) => string
  /** How many drafts each turn kept; a turn absent from it offers nothing. */
  draftCounts: ReadonlyMap<string, number>
  /** Opens the named turn's drafts. */
  onOpen: (turnId: string) => void
}

/**
 * Props for a {@link TurnControl}.
 */
type TurnControlProps = {
  /** The control's accessible name, which its icon stands in for on screen. */
  label: string
  /** What pressing it does. */
  onClick: () => void
  /** Classes of its own, laid over the look every turn control shares. */
  className?: string
  /** The icon, with anything drawn over it. */
  children: React.ReactNode
}

/**
 * One of a turn's controls: a small icon button, faint until hovered.
 */
function TurnControl({ label, onClick, className, children }: TurnControlProps) {
  return (
    <Button
      variant="ghost"
      size="icon"
      aria-label={label}
      onClick={onClick}
      className={cn('size-6 text-muted/60 hover:text-foreground', className)}
    >
      {children}
    </Button>
  )
}

/**
 * Props for a single {@link DefenseTurn}.
 */
type DefenseTurnProps = {
  /** The message this turn renders. */
  turn: Turn
  /**
   * Which of the examiner's replies it is, shown beside the role; null on any other turn, or where the replies go
   * unnumbered.
   */
  replyNumber: number | null
  /** Whether something outside the conversation currently points at this turn. */
  isPointedAt: boolean
  /** Picking the conversation up again from here; null where the reader keeps no place in it. */
  unreadMark: TurnMark | null
  /** Writing a note about this reply; null where the reader writes none, or on a turn no note stands against. */
  noteMark: TurnMark | null
  /** Reading the drafts behind this reply; null where the reader isn't allowed to see them. */
  draftsMark: TurnDraftsMark | null
  /** How long its author took over this turn, in milliseconds; null where no timing is shown for it. */
  durationMs: number | null
  /** Whether the drawings cut out of its photos for Mathilda show under them. */
  showsDrawings: boolean
  /** The localized role label shown above the message. */
  label: string
  /** Whether this turn just arrived and should fade in. */
  animate: boolean
  /** Whether this reply has already been reported. */
  isReported: boolean
  /** Rewinds the conversation to this turn; null where the reader can't rewind. */
  onRewind: (() => void) | null
  /**
   * Says what went wrong with this reply, or revises what was already said, leaving the turn as it stands; null
   * on a turn with nothing to report, or where the reader can't report.
   */
  onReport: (() => void) | null
}

/**
 * Renders one message of a defense conversation, styled by who authored it, with its body rendered as
 * read-only rich math and the photos it was sent with under it.
 *
 * Its controls are never hover-revealed, and kept low-emphasis instead: a hover- or focus-toggled control
 * fights a Safari bug where the modal's `backdrop-filter` panel leaves hidden descendants painted as stale
 * ghosts, and a persistent control sidesteps it entirely.
 *
 * A standing report shows whichever way round, since acting on the conversation and seeing what was said
 * about it are two different things: a reader who can't change a report still has to see it.
 */
export function DefenseTurn({
  turn,
  replyNumber,
  isPointedAt,
  label,
  animate,
  isReported,
  onRewind,
  onReport,
  unreadMark,
  noteMark,
  draftsMark,
  durationMs,
  showsDrawings,
}: DefenseTurnProps) {
  // Defense copy
  const t = useTranslations('defense')

  // The look for this turn's author
  const style = TURN_STYLES[turn.role]

  // Whether the viewer asked to minimize motion
  const reducedMotion = useReducedMotion()

  // The entrance animation as decided at mount, so a transcript reconcile mid-fade can't cut it short
  const [entranceAnimation] = useState(animate)

  // The turn itself, which a draft the backend hasn't taken yet doesn't have. Pulled out because narrowing it
  // away doesn't survive into the control's own handler.
  const turnId = turn.id

  // How many drafts this reply went through, or null on one held before they were kept
  const draftCount =
    draftsMark === null || turnId === null ? null : (draftsMark.draftCounts.get(turnId) ?? null)

  // Whether anything is written across the top of the turn: its author on a turn with no box to say who
  // wrote it, its number where the replies are counted, or how long it took
  const hasHeaderRow = !style.hasOwnBox || replyNumber !== null || durationMs !== null

  return (
    <div
      {...TURN_ID_ATTRIBUTE.stamp(turnId)}
      className={cn(
        'space-y-0.5',
        style.container,
        // A turn with no header row still has to keep its own text out from under the controls
        !hasHeaderRow && 'relative pr-10',
        // A ring, not a tint: the tint is what says who authored the turn
        isPointedAt && 'rounded-lg ring-2 ring-inset ring-focus/60',
        // A role with no box of its own needs the padding for the ring to clear the text
        isPointedAt && !style.hasOwnBox && 'px-4 py-3',
        entranceAnimation &&
          !reducedMotion &&
          'animate-in fade-in slide-in-from-bottom-2 duration-300 transition-none'
      )}
    >
      {/* Who wrote it, for a reader who cannot see the box that would otherwise say so */}
      {!hasHeaderRow && <span className="sr-only">{label}</span>}

      {/* The author label, with the turn's controls at the row's trailing edge so they never cover the
          message body. A turn that names nobody keeps no row: its controls sit over the body's own top
          corner instead, which is why the body clears a gutter for them */}
      <div
        className={cn(
          'flex items-center justify-between gap-2',
          !hasHeaderRow && 'pointer-events-none absolute inset-x-0 top-0 justify-end px-3.5 py-2'
        )}
      >
        {/* Which reply the turn is, who authored it, and how long it took them */}
        <div className={cn('flex min-w-0 items-baseline gap-2', !hasHeaderRow && 'hidden')}>
          {replyNumber !== null && (
            <span className="text-[11px] font-bold tabular-nums text-muted">{replyNumber}</span>
          )}

          {!style.hasOwnBox && (
            <Eyebrow size="sm" className={style.label}>
              {label}
            </Eyebrow>
          )}

          {durationMs !== null && (
            <span className="text-[11px] tabular-nums text-muted">
              {formatDurationMs(durationMs)}
            </span>
          )}
        </div>

        {/* The turn's controls, and whatever has already been said about it. They are pulled in past
            their own box so the label beside them, not their height, is what the row stands at */}
        {(onReport !== null ||
          onRewind !== null ||
          isReported ||
          draftCount !== null ||
          (noteMark !== null && turnId !== null) ||
          (unreadMark !== null && turnId !== null)) && (
          <div
            className={cn(
              '-my-1 flex shrink-0 items-center gap-0.5',
              style.actionsInset,
              // The row itself takes no clicks where it lies over the body; its controls still do
              !hasHeaderRow && 'pointer-events-auto'
            )}
          >
            {/* Say what went wrong with a reply. A reported one keeps the control and carries a filled flag,
                so the student can see what they said and change it */}
            {onReport !== null && (
              <TurnControl
                label={isReported ? t('reported') : t('report')}
                onClick={onReport}
                className={cn(isReported && 'text-muted-foreground')}
              >
                <Flag size={14} className={cn(isReported && 'fill-current')} />
              </TurnControl>
            )}

            {/* The same mark with nothing to click, for a reader who is only reading */}
            {onReport === null && isReported && (
              <span
                role="img"
                aria-label={t('reported')}
                className="flex size-6 items-center justify-center text-muted-foreground"
              >
                <Flag size={14} className="fill-current" aria-hidden="true" />
              </span>
            )}

            {/* Rewind the conversation to this turn */}
            {onRewind !== null && (
              <TurnControl label={t('rewind')} onClick={onRewind}>
                <Undo2 size={14} />
              </TurnControl>
            )}

            {/* Read the drafts this reply went through before it was sent. A reply that took more than one
                carries how many, since a run that had to be sent back is the one worth opening */}
            {draftCount !== null && turnId !== null && draftsMark !== null && (
              <TurnControl
                label={draftsMark.label(draftCount)}
                onClick={() => draftsMark.onOpen(turnId)}
                className="relative"
              >
                <Layers size={14} />
                {draftCount > 1 && (
                  <span className="absolute right-0 top-0 text-[9px] font-semibold leading-none">
                    {draftCount}
                  </span>
                )}
              </TurnControl>
            )}

            {/* Write a note about this reply */}
            {noteMark !== null && turnId !== null && (
              <TurnControl label={noteMark.label} onClick={() => noteMark.onMark(turnId)}>
                <StickyNote size={14} />
              </TurnControl>
            )}

            {/* Pick the conversation up again from here. Every turn's reads the same: the line drawn across
                the transcript is what says where the reading currently stops */}
            {unreadMark !== null && turnId !== null && (
              <TurnControl label={unreadMark.label} onClick={() => unreadMark.onMark(turnId)}>
                <Mail size={14} />
              </TurnControl>
            )}
          </div>
        )}
      </div>

      {/* The message body as read-only rich math */}
      <div className={style.body}>
        <RichMathEditorRenderer content={turn.content} />
      </div>

      {/* The photos it was sent with */}
      {turn.photos.length > 0 && (
        <DefenseTurnPhotos photos={turn.photos} showsDrawings={showsDrawings} />
      )}
    </div>
  )
}
