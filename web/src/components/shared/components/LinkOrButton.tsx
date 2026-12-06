import type { ButtonHTMLAttributes, ComponentProps, ReactElement, Ref } from 'react'

import { AppLink } from '@/components/shared/components/AppLink'

/**
 * Props of a {@link LinkOrButton} with somewhere to go: anything an {@link AppLink} takes but `plain`, since the
 * caller's classes are the whole look.
 */
export type LinkElementProps = Omit<ComponentProps<typeof AppLink>, 'plain'>

/**
 * Props of a {@link LinkOrButton} that acts on the page: anything a `<button>` takes.
 */
export type ButtonElementProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** Handle onto the button. */
  ref?: Ref<HTMLButtonElement>
}

/**
 * Props for the {@link LinkOrButton} component, a link's or a button's. Its two signatures keep them apart, so a
 * prop only one of the elements takes is refused on the other.
 */
export type LinkOrButtonProps = LinkElementProps | ButtonElementProps

/**
 * A link, for somewhere to go. It draws nothing of its own, so a look built on it reads the same as on the button.
 */
export function LinkOrButton(props: LinkElementProps): ReactElement
/**
 * A button, for an action on the page. It draws nothing of its own, so a look built on it reads the same as on the
 * link.
 */
export function LinkOrButton(props: ButtonElementProps): ReactElement
export function LinkOrButton(props: LinkOrButtonProps) {
  // Somewhere to go: a link
  if ('href' in props) {
    return <AppLink plain {...props} />
  }

  // The button's type, one that submits no form unless the caller sets another
  const { type = 'button', ...rest } = props

  // Acting on the page: a button
  return <button type={type} {...rest} />
}
