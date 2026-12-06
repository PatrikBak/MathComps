'use client'

import { ChevronDown, ChevronUp } from 'lucide-react'
import type { ComponentProps } from 'react'

import { TruncatedText } from '@/components/shared/components/TruncatedText'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * The floating panel a select opens, drawn by its options element through `as`. Where it goes and how big it
 * may be is useSelectPanel's, written onto the element as it moves.
 *
 * The scroll padding matches the real one, so scrolling a row into view stops short of the panel's edge
 * rather than parking the row above it half cut off.
 */
export function SelectPanelSurface({ className, ...panelProps }: ComponentProps<'div'>) {
  // The panel, with whatever its options element hands over
  return (
    <div
      {...panelProps}
      className={cn(
        'scrollbar-visible overflow-y-auto scroll-p-0.5 sm:scroll-p-1 p-0.5 sm:p-1',
        // The house floating panel, on a fill and a shadow of its own
        'floating-panel bg-surface/95 shadow-2xl backdrop-blur',
        className
      )}
    />
  )
}

/**
 * One row of the panel, drawn by its option element through its `as`. That element marks the row under the
 * pointer or the keyboard with `data-focus`, and the picked one with `data-selected`.
 */
export function SelectOptionRow({ className, ...rowProps }: ComponentProps<'div'>) {
  // The row, tinted while focused and outlined while picked
  return (
    <div
      {...rowProps}
      className={cn(
        'flex items-center justify-between gap-2 sm:gap-3 rounded-md px-2.5 sm:px-3 py-1.5 sm:py-2',
        'cursor-pointer transition-colors',
        'data-focus:bg-foreground/5',
        'data-selected:bg-focus/10 data-selected:ring-1 data-selected:ring-inset data-selected:ring-focus/30',
        className
      )}
    />
  )
}

/**
 * Props of {@link SelectOptionLabel}.
 */
type SelectOptionLabelProps = {
  /** The choice's label. */
  children: string
}

/**
 * How a choice reads inside the panel.
 */
export function SelectOptionLabel({ children }: SelectOptionLabelProps) {
  // The label, cut short where the panel is too narrow for it
  return (
    <TruncatedText className="text-xs sm:text-sm font-medium text-foreground">
      {children}
    </TruncatedText>
  )
}

/**
 * Props of {@link SelectChevron}.
 */
type SelectChevronProps = {
  /** Whether the panel is open. */
  open: boolean
}

/**
 * The arrow saying which way the panel will go.
 */
export function SelectChevron({ open }: SelectChevronProps) {
  // The arrow pointing the way the panel will go
  const Chevron = open ? ChevronUp : ChevronDown

  return <Chevron className="h-3.5 w-3.5 sm:h-4 sm:w-4" aria-hidden="true" />
}
