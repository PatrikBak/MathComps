import type { ComponentProps, MouseEventHandler } from 'react'

import type { AppLink } from '@/components/shared/components/AppLink'
import { isPlainClick } from '@/components/shared/utils/event-utils'

/**
 * The props of a link that a plain click acts on without leaving the page. A click held with a modifier is left to the
 * browser, which opens the link in a new tab or window.
 */
export type InPlaceLink = {
  /** Where the link goes when the browser follows it. */
  href: ComponentProps<typeof AppLink>['href']
  /** Never fetched ahead, since a plain click stays on the page. */
  prefetch: false
  /** Acts on a plain click in place of following the link. */
  onClick: MouseEventHandler<HTMLAnchorElement>
}

/**
 * Gives the {@link InPlaceLink} props of a link.
 *
 * @param href - Where the link goes when the browser follows it.
 * @param action - What a plain click does, handed the link clicked.
 * @returns The link's props.
 */
export function inPlaceLink(
  href: InPlaceLink['href'],
  action: (link: HTMLAnchorElement) => void
): InPlaceLink {
  // A function which acts on a plain click in place of following the link
  const onClick: MouseEventHandler<HTMLAnchorElement> = (event) => {
    // A click held with a modifier is left to the browser
    if (!isPlainClick(event)) return

    // The link itself is not followed
    event.preventDefault()

    // The page acts on the click instead
    action(event.currentTarget)
  }

  // The link's props
  return { href, prefetch: false, onClick }
}
