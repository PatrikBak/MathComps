import { type LucideIcon, ThumbsDown, ThumbsUp } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { Tooltip } from '@/components/shared/components/Tooltip'
import { cn } from '@/components/shared/utils/css-utils'

import type { CommentReactionDto, CommentReactionKind } from '../services/comment-api-types'

/** Each reaction's icon. */
const REACTION_ICONS: Record<CommentReactionKind, LucideIcon> = {
  thumbsUp: ThumbsUp,
  thumbsDown: ThumbsDown,
}

/**
 * Props for the {@link ReactionControl} component.
 */
type ReactionControlProps = {
  /** Which reaction the control stands for. */
  kind: CommentReactionKind
  /** Every reaction on the comment, oldest first. */
  reactions: CommentReactionDto[]
  /** Whether the reader holds this reaction. */
  isPressed: boolean
  /** A function which presses one of the reactions, absent when the comment can't be reacted to. */
  onPress: ((kind: CommentReactionKind) => void) | undefined
}

/**
 * The control for one kind of reaction on a comment: its icon presses it, and its count lists who gave it, on hover or
 * on a tap. The icon is inert where the comment can't be reacted to.
 */
export function ReactionControl({ kind, reactions, isPressed, onPress }: ReactionControlProps) {
  // Comment copy
  const tComments = useTranslations('comments')

  // Plural copy
  const tPlurals = useTranslations('plurals')

  // The reactions of this kind, oldest first
  const givers = reactions.filter((reaction) => reaction.kind === kind)

  // The names of who gave this reaction, oldest first, leaving out anybody with no name to show
  const names = givers.flatMap((reaction) => (reaction.name === null ? [] : [reaction.name]))

  // How many gave this reaction with no name to show
  const unnamedCount = givers.length - names.length

  // The reaction's icon
  const Icon = REACTION_ICONS[kind]

  // The reaction's name
  const label = tComments(kind)

  // The icon, filled while the reader holds the reaction
  const icon = <Icon size={14} className={cn(isPressed && 'fill-current')} />

  // The count, named after its reaction for a screen reader
  const count = (
    <>
      <span className="sr-only">{label} </span>
      {givers.length}
    </>
  )

  return (
    <div
      className={cn(
        'flex items-center gap-2 text-xs tabular-nums',
        isPressed ? 'text-focus-light' : 'text-muted'
      )}
    >
      {/* Icon */}
      {onPress ? (
        // A button pressing the reaction, where the comment can be reacted to, its tap area padded out to the
        // count's
        <button
          type="button"
          aria-label={label}
          aria-pressed={isPressed}
          title={label}
          onClick={() => onPress(kind)}
          className={cn('p-1 -m-1 transition-colors', !isPressed && 'hover:text-foreground')}
        >
          {icon}
        </button>
      ) : (
        // The bare icon otherwise
        icon
      )}

      {/* Count */}
      {givers.length > 0 ? (
        // A button listing who gave the reaction, one per line, the nameless ones counted at the end, its tap area
        // padded out to the icon's
        <Tooltip
          placement="top"
          content={
            <ul>
              {names.map((name) => (
                <li key={name}>{name}</li>
              ))}
              {unnamedCount > 0 && (
                <li className="text-muted">{tPlurals('unnamedUsers', { count: unnamedCount })}</li>
              )}
            </ul>
          }
        >
          <button
            type="button"
            className={cn('p-1 -m-1 transition-colors', !isPressed && 'hover:text-foreground')}
          >
            {count}
          </button>
        </Tooltip>
      ) : (
        // A plain zero when nobody has given this reaction
        <span>{count}</span>
      )}
    </div>
  )
}
