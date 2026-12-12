import type { LinkProps } from 'next/link'
import type { ComponentProps } from 'react'
import React, { forwardRef } from 'react'

import { cn } from '@/components/shared/utils/css-utils'
import { Link } from '@/i18n/navigation'

import { isExternalHref } from '../utils/url-utils'

/**
 * A destination named by its route rather than by a path built out of it, which is the only form a
 * localized route with a dynamic segment or a query can be named in: a built path matches no route,
 * so next-intl carries it through as itself and the reader reaches the localized one by being
 * redirected off it.
 */
export type RouteHref = {
  /** The canonical route, dynamic segments and all. */
  pathname: string
  /** What fills those segments, by segment name. */
  params?: Record<string, string>
  /** What to hang off the address; a parameter given a list repeats once per value. */
  query?: Record<string, string | string[] | undefined>
}

/**
 * Props for the {@link AppLink} component.
 */
type AppLinkProps = Omit<React.AnchorHTMLAttributes<HTMLAnchorElement>, 'href'> & {
  /**
   * The destination URL. Can be:
   * - An internal path (e.g., `/about`)
   * - An external URL (e.g., `https://example.com`)
   * - A hash anchor (e.g., `#section`, `/#hero`)
   * - A {@link RouteHref}, which is what a localized route with a dynamic segment or a query needs
   */
  href: string | RouteHref
  /**
   * Controls Next.js prefetching behavior for internal links.
   * Has no effect on external links or hash anchors.
   *
   * @default true
   */
  prefetch?: LinkProps['prefetch']
  /**
   * Called as a click on an internal link starts its client-side navigation, which it can cancel.
   * A click opening a new tab never reaches it, and neither does one on an external link or a hash
   * anchor.
   */
  onNavigate?: LinkProps['onNavigate']
  /**
   * Force external link behavior (renders `<a>` instead of Next.js `Link`),
   * bypassing the automatic URL detection.
   *
   * Useful when the URL pattern doesn't match typical external URLs but should
   * still be treated as external (e.g., protocol-relative URLs, internal document paths).
   */
  external?: boolean
  /**
   * Open the link in a new browser tab.
   * Automatically adds `target="_blank"` and `rel="noopener noreferrer"` for security.
   */
  newTab?: boolean
  /**
   * Skip the default color/hover styling so the caller's className fully controls appearance.
   * Use when the link carries its own color that must not shift to the default on hover.
   */
  plain?: boolean
}

/**
 * Unified link component that handles both internal and external navigation.
 *
 * Automatically detects external URLs and renders the appropriate element:
 * - **Internal links**: Uses Next.js `Link` for client-side navigation with prefetching
 * - **External links**: Uses native `<a>` tag
 * - **Hash anchors**: Uses native `<a>` tag (Next.js `Link` can interfere with same-page scrolling)
 *
 * Provides consistent styling and security defaults (`rel="noopener noreferrer"` for new tabs).
 */
export const AppLink = forwardRef<HTMLAnchorElement, AppLinkProps>(
  ({ href, className, children, prefetch, onNavigate, newTab, external, plain, ...rest }, ref) => {
    // Apply the default link styling, unless the caller opts out to control appearance itself
    const classes = plain
      ? cn(className)
      : cn('text-muted hover:text-foreground transition-colors duration-300', className)

    // A destination named by its route is always one of ours, and carries nothing a string check reads
    const isRoute = typeof href !== 'string'

    // Determine if this should behave as an external link:
    // - Explicitly marked as external, OR
    // - Detected as external by URL pattern (starts with http:// or https://)
    const isExternal = isRoute ? false : (external ?? isExternalHref(href))

    // Configure new tab behavior with security attributes
    const target = newTab ? '_blank' : undefined
    const rel = target ? 'noopener noreferrer' : undefined

    // Use native <a> for:
    // - External links (no client-side navigation needed)
    // - Pure hash anchors ("#section") — Next.js Link would add locale prefix and break scrolling
    // - Root hash anchors ("/#section") — same reason
    if (!isRoute && (isExternal || href.startsWith('#') || href.startsWith('/#'))) {
      return (
        <a ref={ref} href={href} className={classes} target={target} rel={rel} {...rest}>
          {children}
        </a>
      )
    }

    // Internal links use Next.js Link for:
    // - Client-side navigation (no full page reload)
    // - Automatic prefetching (configurable)
    // - Locale-aware routing via i18n/navigation
    // Note: Paths with hash or query params (e.g., "/page#section", "/page?x=1") work correctly
    return (
      <Link
        ref={ref}
        href={href as ComponentProps<typeof Link>['href']}
        prefetch={prefetch ?? true}
        onNavigate={onNavigate}
        className={classes}
        target={target}
        rel={rel}
        {...rest}
      >
        {children}
      </Link>
    )
  }
)
AppLink.displayName = 'AppLink'
