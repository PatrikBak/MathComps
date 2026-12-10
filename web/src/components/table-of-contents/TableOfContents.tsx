'use client'

import { useTranslations } from 'next-intl'

import { AppLink } from '@/components/shared/components/AppLink'
import { cn } from '@/components/shared/utils/css-utils'

import { useTableOfContentsNavigation } from './hooks/use-table-of-contents-navigation'
import type { TableOfContentsItem, TableOfContentsProps } from './table-of-contents-types'

/**
 * Props for the TocLinks presentational component.
 */
type TocLinksProps = {
  /** Array of table of contents items to render */
  items: TableOfContentsItem[]
  /** Index of the currently active item (highlighted) */
  activeIndex: number | undefined
  /** Callback invoked when a TOC link is clicked */
  onItemClick: (id: string) => void
}

/**
 * List of table-of-contents links.
 */
function TocLinks({ items, activeIndex, onItemClick }: TocLinksProps) {
  return (
    <ul className="space-y-0">
      {items.map((item, index) => {
        // Calculate indentation based on level
        const indentPx = (item.level - 1) * 20

        // Whether this entry is the one in view, which fills its row lighter
        const isActive = activeIndex === index

        return (
          <li key={item.id}>
            <AppLink
              href={`#${item.id}`}
              plain
              onClick={(event) => {
                event.preventDefault()
                onItemClick(item.id)
              }}
              className={cn(
                'block rounded-md text-sm transition-all duration-200',
                'py-1.5 px-3 flex items-start gap-2',
                {
                  'bg-wash-strong text-foreground font-medium': isActive,
                  'text-muted-foreground hover:bg-hover hover:text-foreground': !isActive,
                }
              )}
              style={{
                marginLeft: `${indentPx}px`,
              }}
            >
              <span
                className={cn(
                  'text-xs font-mono shrink-0 min-w-[1.25rem] pt-0.5 text-right flex items-center justify-end',
                  isActive ? 'text-muted-foreground' : 'text-muted'
                )}
              >
                {item.icon ?? item.label}
              </span>
              <span className="leading-snug">{item.title}</span>
            </AppLink>
          </li>
        )
      })}
    </ul>
  )
}

/**
 * Table of contents with scroll-spy highlighting and deep-link support.
 * Desktop-only component that displays as a fixed sidebar on large screens.
 *
 * Features:
 * - Scroll-spy tracking of active section
 * - Deep-link support via URL hash
 * - Scroll navigation with header offset, smooth unless the reader asked for less motion
 * - Automatic highlighting of current section
 */
export function TableOfContents({ items }: TableOfContentsProps) {
  // Translations for UI labels
  const t = useTranslations('navigation')

  // Use shared navigation hook
  const { activeIndex, handleNavigationClick } = useTableOfContentsNavigation({
    items,
  })

  return (
    <>
      <div className="hidden lg:block lg:sticky lg:top-24">
        <div
          className={cn(
            'rounded-xl bg-panel border border-hairline',
            'p-5 font-variant-numeric-tabular-nums hyphens-none leading-relaxed text-[0.95rem] max-h-[80vh] overflow-y-auto'
          )}
        >
          <h3 className="text-sm font-semibold text-foreground flex items-center gap-2 mb-4">
            <span className="w-1.5 h-1.5 rounded-full bg-focus"></span>
            {t('tableOfContents')}
          </h3>
          <nav className="text-sm">
            <TocLinks items={items} activeIndex={activeIndex} onItemClick={handleNavigationClick} />
          </nav>
        </div>
      </div>
    </>
  )
}
