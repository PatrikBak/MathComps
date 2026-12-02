'use client'

import { useDisclosure } from '@mantine/hooks'
import { ChevronDown, ChevronUp, TableOfContentsIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useCallback } from 'react'

import { FOCUS_RING_INSET_CLASS } from '@/components/shared/components/Button'
import { cn } from '@/components/shared/utils/css-utils'
import { usePageScrollProgress } from '@/hooks/use-page-scroll-progress'

import { useTableOfContentsNavigation } from './hooks/use-table-of-contents-navigation'
import type { TableOfContentsProps } from './table-of-contents-types'

/**
 * Mobile table of contents: a strip fixed to the foot of the screen that names the section being read and grows
 * upward into the whole contents. A line along its top edge fills as the reader scrolls through the page.
 */
export function MobileTableOfContents({ items }: TableOfContentsProps) {
  // Navigation translations
  const t = useTranslations('navigation')

  // Whether the contents are open, and the controls that change it
  const [isOpen, { toggle, close }] = useDisclosure(false)

  // The index of the section being read, and a function going to another section
  const { activeIndex, handleNavigationClick } = useTableOfContentsNavigation({ items })

  // How much of the page is scrolled through
  const scrollProgress = usePageScrollProgress()

  // The section being read, absent until the page's sections are first measured after loading
  const activeItem = activeIndex === undefined ? undefined : items[activeIndex]

  // A function which centres the row of the section being read whenever the open contents show it
  const centreActiveRow = useCallback((row: HTMLButtonElement | null) => {
    row?.scrollIntoView({ block: 'center' })
  }, [])

  // A function which goes to a section and folds the contents away
  const handleNavigate = (id: string) => {
    // Fold the contents away
    close()

    // Go to the section
    handleNavigationClick(id)
  }

  return (
    <>
      {/* Scrim, while the contents are open */}
      {isOpen && (
        <div
          className="fixed inset-0 z-sticky bg-background/60 lg:hidden"
          onClick={close}
          aria-hidden="true"
        />
      )}

      {/* Strip */}
      <div
        className={cn(
          'page-backdrop fixed inset-x-0 bottom-0 z-sheet lg:hidden',
          'border-t border-foreground/10 pb-[env(safe-area-inset-bottom)]'
        )}
      >
        {/* How much of the page is scrolled through, filling the strip's top hairline */}
        <div className="absolute inset-x-0 -top-px h-px" aria-hidden="true">
          <div
            className="h-full origin-left bg-indigo-300"
            style={{ transform: `scaleX(${scrollProgress})` }}
          />
        </div>

        {/* Contents, while open */}
        {isOpen && (
          <nav className="max-h-[60vh] overflow-y-auto overscroll-contain border-b border-foreground/10 px-2 pt-3 pb-2">
            <ul className="space-y-0.5">
              {items.map((item, index) => {
                // Whether it is the section being read
                const isActive = index === activeIndex

                // Whether it heads a chapter
                const isChapter = item.level === 1

                // How far a chapter row's number sits from the row's start edge, in rem
                const chapterInsetRem = 0.75

                // The extra inset a row gets per level below a chapter, in rem
                const levelIndentRem = 1.5

                // How far this row's number sits from its start edge, in rem
                const startInsetRem = chapterInsetRem + (item.level - 1) * levelIndentRem

                return (
                  <li key={item.id}>
                    <button
                      ref={isActive ? centreActiveRow : null}
                      type="button"
                      onClick={() => handleNavigate(item.id)}
                      aria-current={isActive ? 'location' : undefined}
                      style={{ paddingLeft: `${startInsetRem}rem` }}
                      className={cn(
                        'flex w-full items-baseline gap-2.5 rounded-md border py-2 pr-3 text-left text-sm',
                        'transition-colors',
                        FOCUS_RING_INSET_CLASS,
                        isActive
                          ? 'border-focus-light/50 bg-focus/45 text-focus-foreground'
                          : 'border-transparent text-muted-foreground hover:bg-foreground/5 hover:text-foreground'
                      )}
                    >
                      {/* Number */}
                      <span
                        className={cn(
                          'flex w-6 shrink-0 justify-end self-center tabular-nums',
                          isActive ? 'text-focus-foreground' : 'text-indigo-300'
                        )}
                      >
                        {item.icon ?? item.label}
                      </span>

                      {/* Title */}
                      <span
                        className={cn(
                          'leading-snug',
                          isChapter && 'font-medium',
                          isChapter && !isActive && 'text-foreground'
                        )}
                      >
                        {item.title}
                      </span>
                    </button>
                  </li>
                )
              })}
            </ul>
          </nav>
        )}

        {/* Toggle */}
        <button
          type="button"
          onClick={toggle}
          aria-expanded={isOpen}
          className={cn(
            'flex w-full items-center gap-3 px-4 py-3 text-left text-sm',
            FOCUS_RING_INSET_CLASS
          )}
        >
          {/* Label: the section being read, or the contents' name while open or before any section is known */}
          {isOpen || activeItem === undefined ? (
            <>
              <TableOfContentsIcon
                className="h-4 w-4 shrink-0 text-indigo-300"
                aria-hidden="true"
              />
              <span className="min-w-0 flex-1 font-medium text-foreground">
                {t('tableOfContents')}
              </span>
            </>
          ) : (
            <span className="flex min-w-0 flex-1 items-baseline gap-2">
              <span className="sr-only">{t('tableOfContents')}:</span>
              <span className="shrink-0 tabular-nums text-indigo-300">
                {activeItem.icon ?? activeItem.label}
              </span>
              <span className="truncate font-medium text-foreground">{activeItem.title}</span>
            </span>
          )}

          {/* Chevron, pointing the way the contents move */}
          {isOpen ? (
            <ChevronDown className="h-4 w-4 shrink-0 text-muted" aria-hidden="true" />
          ) : (
            <ChevronUp className="h-4 w-4 shrink-0 text-muted" aria-hidden="true" />
          )}
        </button>
      </div>
    </>
  )
}
