import * as PopoverPrimitive from '@radix-ui/react-popover'
import * as React from 'react'

import { cn } from '../utils/css-utils'
import {
  type FloatingPanelContentProps,
  type FloatingPanelSurface,
  WINDOW_EDGE_CLEARANCE_PX,
} from './DropdownMenu'

/** The fill of the panel over each surface it can open over. */
const FILL_CLASS = {
  page: 'floating-panel-over-page',
  card: 'floating-panel-over-card',
} satisfies Record<FloatingPanelSurface, string>

/** Root component that manages open/close state of the popover. */
export const Popover = PopoverPrimitive.Root

/** Button (or custom element via `asChild`) that toggles the popover. */
export const PopoverTrigger = PopoverPrimitive.Trigger

/**
 * Positioned content panel rendered inside a portal.
 * Provides the house panel chrome, its motion, and the padding its rows sit in. A panel taller than the room the
 * window leaves for it scrolls inside itself.
 */
export const PopoverContent = React.forwardRef<
  React.ComponentRef<typeof PopoverPrimitive.Content>,
  React.ComponentPropsWithoutRef<typeof PopoverPrimitive.Content> & FloatingPanelContentProps
>(({ className, align = 'start', sideOffset = 4, opensOver = 'page', ...props }, ref) => (
  <PopoverPrimitive.Portal>
    <PopoverPrimitive.Content
      ref={ref}
      align={align}
      sideOffset={sideOffset}
      className={cn(
        'floating-panel floating-panel-motion min-w-[8rem] p-1',
        FILL_CLASS[opensOver],
        // No taller than the room the window leaves on its side of the trigger, scrolling the rest
        'max-h-[var(--radix-popover-content-available-height)] overflow-y-auto overscroll-contain',
        className
      )}
      // Kept clear of the window's edges
      collisionPadding={WINDOW_EDGE_CLEARANCE_PX}
      {...props}
    />
  </PopoverPrimitive.Portal>
))
PopoverContent.displayName = PopoverPrimitive.Content.displayName

/**
 * A selectable row inside the popover — a plain button styled like a menu item.
 * Without a menu's roving focus, it highlights on hover rather than on focus.
 */
export const PopoverItem = React.forwardRef<
  React.ComponentRef<'button'>,
  React.ComponentPropsWithoutRef<'button'>
>(({ className, type = 'button', ...props }, ref) => (
  <button
    ref={ref}
    type={type}
    className={cn(
      'relative flex w-full cursor-pointer select-none items-center rounded-sm px-2 py-1.5 text-left text-sm transition-colors focus:outline-hidden',
      'hover:bg-foreground/5 hover:text-foreground focus-visible:bg-foreground/5 focus-visible:text-foreground',
      'disabled:pointer-events-none disabled:opacity-50',
      className
    )}
    {...props}
  />
))
PopoverItem.displayName = 'PopoverItem'

/** Horizontal divider between groups of popover items. */
export const PopoverSeparator = React.forwardRef<
  React.ComponentRef<'div'>,
  React.ComponentPropsWithoutRef<'div'>
>(({ className, ...props }, ref) => (
  <div ref={ref} className={cn('-mx-1 my-1 h-px bg-foreground/10', className)} {...props} />
))
PopoverSeparator.displayName = 'PopoverSeparator'
