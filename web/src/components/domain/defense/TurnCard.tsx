import type { ReactElement, ReactNode } from 'react'

import { Eyebrow } from '@/components/shared/components/Eyebrow'
import { cn } from '@/components/shared/utils/css-utils'
import { formatDurationMs } from '@/components/shared/utils/duration-utils'

import type { TurnRole } from './turn-role'
import { TurnBody } from './TurnBody'

/**
 * How a role's turns are drawn: the examiner's as the bare ambient voice, the student's as a brand-tinted
 * card. The brand violet is the examiner's own color, so her name carries it and the student's stays neutral.
 */
type TurnLook = {
  /**
   * Whether the turn draws a box of its own, rather than sitting bare in the transcript.
   *
   * Also what settles whether its author is named on screen: the box is what says who wrote it, so a boxed
   * turn would only be repeating itself.
   */
  hasOwnBox: boolean
  /** Classes for the turn's box. */
  box: string
  /** Classes for the room inside the box, which the controls stand in too when they lie over the message. */
  padding: string
  /** Classes pulling the controls out past the box's room, so every turn's controls share one axis. */
  controlsInset: string
  /** Classes for the author's name. */
  label: string
}

/** The look of each role's turns. */
const LOOKS: Record<TurnRole, TurnLook> = {
  examiner: {
    hasOwnBox: false,
    box: '',
    padding: '',
    controlsInset: '',
    label: 'text-brand-light',
  },
  candidate: {
    hasOwnBox: true,
    box: 'rounded-lg bg-brand/tint',
    padding: 'px-3.5 py-2',
    controlsInset: '-mr-3.5',
    label: 'text-muted',
  },
}

/**
 * Props for the {@link TurnCard} component.
 */
type TurnCardProps = {
  /** Who wrote the turn. */
  role: TurnRole
  /** Its author's name; null where the turn names nobody. */
  label: string | null
  /** Which of the examiner's replies it is; null or absent where the replies go unnumbered. */
  replyNumber?: number | null
  /** How long its author took over it, in milliseconds; null or absent where no timing is shown. */
  durationMs?: number | null
  /** What the reader can do with the turn, and any marks on it, as small icons; null or absent where there are none. */
  controls?: ReactElement | null
  /** Whether something outside the conversation currently points at the turn. */
  isPointedAt?: boolean
  /** Whether the message takes {@link TurnBody}'s tighter math spacing. */
  compact?: boolean
  /** Data attributes stamped on the turn's element. */
  dataAttributes?: Partial<Record<`data-${string}`, string>>
  /** Classes of the turn's own, such as how it comes in. */
  className?: string
  /** The rendered message. */
  children: ReactNode
  /** What the message was sent with, under it. */
  attachments?: ReactNode
}

/**
 * One turn of a defense conversation, drawn the way its author's role is: a bare examiner reply under her
 * name, or a student message in a tinted card. Across its top go its number, its author where the turn has no
 * box to say so, and how long it took, with its controls at the row's trailing edge.
 *
 * A turn with nothing to write across its top keeps no row: its controls lie over the message's top corner,
 * which clears a gutter for them, and its author is read out rather than shown.
 */
export function TurnCard({
  role,
  label,
  replyNumber = null,
  durationMs = null,
  controls = null,
  isPointedAt = false,
  compact = false,
  dataAttributes,
  className,
  children,
  attachments,
}: TurnCardProps) {
  // How this role's turns are drawn
  const look = LOOKS[role]

  // Whether the author's name is shown, which a turn with a box of its own leaves to the box
  const isLabelShown = label !== null && !look.hasOwnBox

  // Whether anything is written across the top of the turn
  const hasHeaderRow = isLabelShown || replyNumber !== null || durationMs !== null

  // Whether there are controls, which lie over the message on a turn with no row for them
  const hasControls = controls !== null

  // Whether anything stands at the top of the turn at all, shown or only read out
  const hasHeader = hasHeaderRow || hasControls || label !== null

  // The turn, drawn the way its author's role is
  return (
    <div
      {...dataAttributes}
      className={cn(
        // The turn anchors what is laid over it, its controls and its name read out, so both move with it
        'relative space-y-0.5',
        look.box,
        look.padding,
        // A turn with no header row lays its controls over itself, keeping its text out from under them
        !hasHeaderRow && hasControls && 'pr-10',
        // A ring, not a tint: the tint is what says who authored the turn
        isPointedAt && 'rounded-lg ring-2 ring-inset ring-focus/edge-strong',
        // A role with no box of its own needs the padding for the ring to clear the text
        isPointedAt && !look.hasOwnBox && 'px-4 py-3',
        className
      )}
    >
      {/* Header, with the controls at the row's trailing edge so they never cover the message. With no row,
          it lies over the message's top corner instead */}
      {hasHeader && (
        <div
          className={cn(
            'flex items-center justify-between gap-2',
            !hasHeaderRow && 'pointer-events-none absolute inset-x-0 top-0 justify-end',
            !hasHeaderRow && look.padding
          )}
        >
          {/* Which reply the turn is, who authored it, and how long it took them */}
          <div className="flex min-w-0 items-baseline gap-2">
            {replyNumber !== null && (
              <span className="text-[11px] font-bold tabular-nums text-muted">{replyNumber}</span>
            )}

            {isLabelShown && (
              <Eyebrow size="sm" className={look.label}>
                {label}
              </Eyebrow>
            )}

            {label !== null && !isLabelShown && <span className="sr-only">{label}</span>}

            {durationMs !== null && (
              <span className="text-[11px] tabular-nums text-muted">
                {formatDurationMs(durationMs)}
              </span>
            )}
          </div>

          {/* Controls, pulled in past their own box so the name beside them, not their height, is what the
              row stands at */}
          {hasControls && (
            <div
              className={cn(
                '-my-1 flex shrink-0 items-center gap-0.5',
                look.controlsInset,
                // The row itself takes no clicks where it lies over the message; its controls still do
                !hasHeaderRow && 'pointer-events-auto'
              )}
            >
              {controls}
            </div>
          )}
        </div>
      )}

      {/* Message */}
      <TurnBody role={role} compact={compact}>
        {children}
      </TurnBody>

      {/* Attachments */}
      {attachments}
    </div>
  )
}
