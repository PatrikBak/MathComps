import {
  type ActionButtonProps,
  Button,
  type ButtonLook,
} from '@/components/shared/components/Button'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * The props of {@link ProblemCardActionButton}: those of a {@link Button} that acts on the page, less the variant and
 * size it sets itself, and with the title required.
 */
type ProblemCardActionButtonProps = Omit<ButtonLook, 'variant' | 'size'> &
  Omit<ActionButtonProps, 'title'> & {
    /** What the action is called. */
    title: string
  }

/**
 * A quiet button holding the icon of one of the actions on a problem's card, squared by the row of actions it stands
 * on. A phone gets the icon smaller.
 */
export function ProblemCardActionButton({
  className,
  title,
  children,
  ...props
}: ProblemCardActionButtonProps) {
  return (
    <Button
      variant="ghost"
      size="icon"
      title={title}
      className={cn(
        // The icon inside, whichever one it is
        '[&_svg]:h-3.5 [&_svg]:w-3.5 sm:[&_svg]:h-[18px] sm:[&_svg]:w-[18px]',
        // A size that snaps at a breakpoint, since the row fitting the actions measures them as they stand
        'transition-[color,background-color,box-shadow,opacity,scale]',
        className
      )}
      {...props}
    >
      {/* The action's name, read out ahead of any count beside the icon */}
      <span className="sr-only">{title}</span>

      {/* The icon, and any count beside it */}
      {children}
    </Button>
  )
}
