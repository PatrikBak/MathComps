import { cva, type VariantProps } from 'class-variance-authority'
import { Loader2 } from 'lucide-react'
import { useTranslations } from 'next-intl'
import type { ReactElement, ReactNode } from 'react'

import {
  type ButtonElementProps,
  type LinkElementProps,
  LinkOrButton,
} from '@/components/shared/components/LinkOrButton'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * The app's button styles.
 *
 * `primary` fills with the brand (violet), kept apart from the focus colour (indigo). `outline` is
 * `subtle` with the fill moved to hover, for a surface that already carries a tint.
 */
const buttonVariants = cva(
  [
    'inline-flex items-center justify-center gap-2 rounded-lg font-medium hyphens-none',
    'transition-all duration-200 active:scale-[0.98] motion-reduce:active:scale-100',
    'disabled:opacity-50 disabled:cursor-not-allowed disabled:pointer-events-none',
    // Unavailable by its ARIA state alone, a control keeps the focus and the pointer, so its title can say why
    'aria-disabled:opacity-50 aria-disabled:cursor-not-allowed aria-disabled:active:scale-100',
  ],
  {
    variants: {
      variant: {
        primary:
          'bg-brand/40 border border-foreground/10 text-brand-foreground hover:bg-brand/60 hover:border-muted/60 hover:shadow-lg',
        secondary:
          'bg-surface/40 border border-foreground/10 text-muted hover:bg-surface/60 hover:border-muted/60 hover:text-muted-foreground',
        ghost: 'text-muted hover:text-foreground hover:bg-foreground/5',
        subtle:
          'bg-foreground/5 border border-foreground/10 text-foreground hover:bg-foreground/10 hover:border-muted/60',
        outline:
          'border border-foreground/10 text-foreground hover:bg-foreground/5 hover:border-muted/60',
        link: 'text-link hover:text-link-hover hover:underline',
        danger:
          'bg-error/15 border border-error/30 text-error hover:bg-error/25 hover:border-error/50',
      },
      size: {
        // A fixed height holds one line only, so the label never wraps
        xs: 'h-7 gap-1.5 rounded-md px-2.5 text-xs whitespace-nowrap',
        sm: 'min-h-9 px-3 text-sm',
        md: 'min-h-11 px-4 text-sm',
        icon: 'h-9 w-9 p-0 rounded-md',
        iconSm: 'size-6 p-0 rounded-md',
      },
      shape: {
        default: '',
        pill: 'rounded-full',
      },
      fullWidth: {
        true: 'w-full',
        false: '',
      },
    },
    compoundVariants: [
      // A link reads as inline text: drop the box sizing and press animation the other variants carry.
      // Colors only, because `transition-all` over a press scale that never changes still promotes the
      // element to its own compositing layer and back, and an icon inside it flickers on the way
      { variant: 'link', class: 'min-h-0 rounded px-0 transition-colors active:scale-100' },
    ],
    defaultVariants: {
      variant: 'secondary',
      size: 'md',
      shape: 'default',
      fullWidth: false,
    },
  }
)

/**
 * How a {@link Button} looks: its variant, size, shape and width.
 */
export type ButtonLook = VariantProps<typeof buttonVariants>

/**
 * Props of a {@link Button} that acts on the page, which can be busy while its action runs.
 */
export type ActionButtonProps = ButtonElementProps & {
  /** Show a spinner and disable the button while an action is in flight. */
  loading?: boolean
}

/**
 * Props for the {@link Button} component: its look, beside a link's props or a button's.
 */
type ButtonProps = ButtonLook & (LinkElementProps | ActionButtonProps)

/**
 * A link wearing the shared button look, for somewhere to go.
 */
export function Button(props: ButtonLook & LinkElementProps): ReactElement
/**
 * The shared button. Every interactive `<button>` in the app should be one of these so tap targets
 * and the disabled/loading states stay consistent.
 */
export function Button(props: ButtonLook & ActionButtonProps): ReactElement
export function Button({ variant, size, shape, fullWidth, className, ...element }: ButtonProps) {
  // The look, the caller's classes over it
  const classes = cn(buttonVariants({ variant, size, shape, fullWidth }), className)

  // Whether the link or button is unavailable by its ARIA state alone
  const isAriaDisabled = element['aria-disabled'] === true || element['aria-disabled'] === 'true'

  // Somewhere to go: a link with the look
  if ('href' in element) {
    // The link's own press handler pulled out
    const { onClick, ...link } = element

    return (
      <LinkOrButton
        {...link}
        // A link unavailable by its ARIA state is not followed
        onClick={isAriaDisabled ? (event) => event.preventDefault() : onClick}
        className={classes}
      />
    )
  }

  // The button's own props, its busy state pulled out
  const { loading = false, disabled, children, onClick, ...rest } = element

  // Acting on the page: a button with the look, and its busy and unavailable states
  return (
    <LinkOrButton
      disabled={disabled || loading}
      // A button unavailable by its ARIA state takes no press, a form's submission included
      onClick={isAriaDisabled ? (event) => event.preventDefault() : onClick}
      // Paired with the live region in the busy label, which is what actually speaks the state
      aria-busy={loading || undefined}
      // The spinner is positioned against the button, so this must beat the caller's class
      className={cn(classes, loading && 'relative')}
      {...rest}
    >
      {loading ? <BusyLabel>{children}</BusyLabel> : children}
    </LinkOrButton>
  )
}

/**
 * Props for the {@link BusyLabel} component.
 */
type BusyLabelProps = {
  /** The button's label. */
  children: ReactNode
}

/**
 * A busy button's label: a spinner over the label, which stays in place holding the width it had. The label goes
 * transparent rather than hidden, which would take the button's name out of the a11y tree.
 *
 * The status line says what the spinner says, for readers it says nothing to. A button disabled the moment it is
 * pressed drops out of the tab order, taking any word of its own state with it.
 *
 * Only a busy button reads the app's translations, so an idle one also draws on a page where they are not loaded.
 */
function BusyLabel({ children }: BusyLabelProps) {
  // Translations for the shared action labels
  const tActions = useTranslations('ui.actions')

  return (
    <>
      {/* Spinner */}
      <span className="absolute inset-0 flex items-center justify-center">
        <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />
      </span>

      {/* Status line */}
      <span role="status" className="sr-only">
        {tActions('busy')}
      </span>

      {/* Label */}
      <span className="inline-flex items-center gap-2 opacity-0">{children}</span>
    </>
  )
}
