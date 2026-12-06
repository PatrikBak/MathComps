import { useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { FacetControl } from './FacetControl'

/**
 * Props for the {@link FacetTogglePill} component.
 */
type FacetTogglePillProps = {
  /** Whether the filter is in force. */
  isOn: boolean
  /** Turns the filter on or off. */
  onToggle: () => void
  /** What the pill says. */
  children: ReactNode
}

/**
 * One yes-or-no filter in a row of facet pills, pressed while it is in force.
 */
export function FacetTogglePill({ isOn, onToggle, children }: FacetTogglePillProps) {
  // The pill, tinted while its filter is in force
  return (
    <FacetControl shape="pill" isActive={isOn} onClick={onToggle} aria-pressed={isOn}>
      {children}
    </FacetControl>
  )
}

/**
 * Props for the {@link FacetClearButton} component.
 */
type FacetClearButtonProps = {
  /** Opens every filter in the row back up. */
  onClear: () => void
}

/**
 * A button opening every filter in a row of facet pills back up.
 */
export function FacetClearButton({ onClear }: FacetClearButtonProps) {
  // Filter copy
  const t = useTranslations('ui.filters')

  return (
    <button
      type="button"
      onClick={onClear}
      className="shrink-0 rounded-md px-2 py-1 text-xs text-muted transition-colors hover:text-foreground"
    >
      {t('clearFilters')}
    </button>
  )
}
