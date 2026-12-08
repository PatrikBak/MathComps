import type { ComponentProps } from 'react'

import { cn } from '@/components/shared/utils/css-utils'

import type { FacetControlShape } from '../model/facet-types'

/** The classes giving each shape its width, its corners and its spacing. */
const SHAPE_CLASSES: Record<FacetControlShape, string> = {
  stacked: 'w-full justify-between rounded-lg px-2.5 py-2 sm:px-3 sm:py-2.5',
  pill: 'w-auto shrink-0 rounded-full px-3 py-1.5',
}

/**
 * Props for the {@link FacetControl} component.
 */
type FacetControlProps = Omit<ComponentProps<'button'>, 'className' | 'type'> & {
  /** How the control sits on the page. */
  shape: FacetControlShape
  /** Whether the control reads as narrowing something, tinted in the focus hue, hover included. */
  isActive: boolean
}

/**
 * The button every facet control is drawn as, a trigger opening a facet's panel or a plain toggle, in its shape
 * and on the light edge they all share.
 */
export function FacetControl({ shape, isActive, ...buttonProps }: FacetControlProps) {
  // The button in its shape, tinted while it narrows something
  return (
    <button
      type="button"
      {...buttonProps}
      className={cn(
        'flex items-center gap-2 border text-xs sm:text-sm text-muted-foreground transition-all',
        'focus-visible:border-focus/edge-strong light-control',
        SHAPE_CLASSES[shape],
        isActive &&
          'border-focus/edge-strong bg-focus/fill text-foreground hover:border-focus hover:bg-focus/fill-strong'
      )}
    />
  )
}
