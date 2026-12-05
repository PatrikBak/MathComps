'use client'

import { Button } from '@/components/shared/components/Button'

/**
 * Visual fields shared by both variants of {@link ActionPill}.
 */
type ActionPillBaseProps = {
  /** Leading icon node. */
  icon: React.ReactNode
  /** Action label. */
  label: string
}

/**
 * Link variant of the {@link ActionPillProps} discriminated union.
 */
type ActionPillLinkProps = ActionPillBaseProps & {
  /** Discriminator */
  kind: 'link'
  /** External target URL. */
  href: string
}

/**
 * Button variant of the {@link ActionPillProps} discriminated union.
 */
type ActionPillButtonProps = ActionPillBaseProps & {
  /** Discriminator */
  kind: 'button'
  /** Click handler. */
  onClick: () => void
}

/**
 * Props for the {@link ActionPill} component.
 */
type ActionPillProps = ActionPillLinkProps | ActionPillButtonProps

/**
 * Neutral pill chip that renders a single action — either as a link or as a button.
 */
export function ActionPill(props: ActionPillProps) {
  // The pill's look, the subtle button rounded fully; px-4 overrides sm's px-3
  const look = { variant: 'subtle', shape: 'pill', size: 'sm', className: 'px-4' } as const

  // Icon plus uppercase muted label
  const content = (
    <>
      {props.icon}
      <span className="text-sm uppercase font-semibold text-muted-foreground">{props.label}</span>
    </>
  )

  // Dispatch on the variant
  switch (props.kind) {
    case 'link':
      return (
        <Button href={props.href} newTab {...look}>
          {content}
        </Button>
      )
    case 'button':
      return (
        <Button onClick={props.onClick} {...look}>
          {content}
        </Button>
      )
  }
}
