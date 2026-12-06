import type { useFloating, useInteractions } from '@floating-ui/react'
import { ChevronDown, ChevronUp } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { cn } from '@/components/shared/utils/css-utils'

import type { FacetControlShape } from '../model/facet-types'
import { FacetControl } from './FacetControl'

/**
 * Whether a trigger of each shape carries the facet's name in its own visible text. One that does states what
 * it was narrowed to and reads as active on its own; one that doesn't leaves both to the heading above it.
 */
const IS_SELF_NAMING: Record<FacetControlShape, boolean> = {
  stacked: false,
  pill: true,
}

/**
 * The props of {@link FacetTrigger}.
 */
type FacetTriggerProps = {
  /** Whether the popover it controls is showing. */
  open: boolean
  /** Floating-ui's refs, for anchoring the popover to this button. */
  refs: ReturnType<typeof useFloating>['refs']
  /** Floating-ui's trigger props. */
  getReferenceProps: ReturnType<typeof useInteractions>['getReferenceProps']
  /** What the button reads when nothing is selected. */
  closedLabel: string
  /**
   * The one selected option's name, where the facet has exactly one to name; null otherwise. Only a
   * self-naming shape reads it, carrying it in place of the facet's own name so that a filtered row states
   * what it was narrowed to rather than only that it was.
   */
  selectedLabel: string | null
  /** How many options are selected. */
  count: number
  /** Name of what the facet filters by, which the accessible name is built around. */
  title: string
  /** How the trigger sits on the page. */
  variant?: FacetControlShape
}

/**
 * The button that opens a facet's popover, reading what the facet was narrowed to and how many
 * options that took.
 */
export function FacetTrigger({
  open,
  refs,
  getReferenceProps,
  closedLabel,
  selectedLabel,
  count,
  title,
  variant = 'stacked',
}: FacetTriggerProps) {
  // Translations for the shared filter controls
  const tFilters = useTranslations('ui.filters')

  // Whether this trigger speaks for itself
  const isSelfNaming = IS_SELF_NAMING[variant]

  // Whether the badge tells the reader anything the visible label doesn't: a self-naming trigger already
  // states the one option standing, so there the number only starts saying something at two
  const showCount = count > (isSelfNaming ? 1 : 0)

  // The trigger, anchoring the popover it opens
  return (
    <FacetControl
      ref={refs.setReference}
      {...getReferenceProps()}
      shape={variant}
      // With something picked and no heading above it to say so, the trigger has to read as active itself
      isActive={isSelfNaming && count > 0}
      aria-haspopup="dialog"
      aria-expanded={open}
      // A self-naming trigger carries the facet's name in its own text, so naming it again here would replace
      // the visible label with different words and swallow the count badge. The others read a fixed closed
      // label, with the facet named by the heading above them, so there it is the accessible name, and it
      // says what the click will do rather than describing the panel that is already up.
      aria-label={
        isSelfNaming
          ? undefined
          : open
            ? tFilters('closePopover')
            : tFilters('openPopover', { name: title.toLowerCase() })
      }
    >
      {/* Label, plus the selected-count badge */}
      <span className="min-w-0 flex items-center gap-2 truncate">
        {/* A self-naming trigger states the one option it was narrowed to, or names the facet; the rest
            read their closed label */}
        <span className="truncate">{isSelfNaming ? (selectedLabel ?? title) : closedLabel}</span>
        {showCount && (
          <span
            className={cn(
              'shrink-0 rounded-full bg-foreground/10 px-1 sm:px-1.5 py-0.5',
              'text-[10px] sm:text-[11px] leading-none'
            )}
            aria-label={tFilters('selectedCount', { count })}
          >
            {count}
          </span>
        )}
      </span>

      {/* Open/closed indicator */}
      <span className="shrink-0 text-muted-foreground">
        {open ? (
          <ChevronUp className="h-3.5 w-3.5 sm:h-4 sm:w-4" aria-hidden="true" />
        ) : (
          <ChevronDown className="h-3.5 w-3.5 sm:h-4 sm:w-4" aria-hidden="true" />
        )}
      </span>
    </FacetControl>
  )
}
