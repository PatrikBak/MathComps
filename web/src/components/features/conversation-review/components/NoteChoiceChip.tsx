import type { ReactNode } from 'react'

import { cn } from '@/components/shared/utils/css-utils'

/**
 * Props for the {@link NoteChoiceChip} component.
 */
type NoteChoiceChipProps = {
  /** The radio group it belongs to, which has to be unique per mounted group. */
  groupName: string
  /** What it says. */
  label: string
  /** What it announces, for a chip whose visible label is a shorthand; the label itself otherwise. */
  accessibleLabel?: string
  /** Whether it is the one picked. */
  isSelected: boolean
  /** Picks it. */
  onSelect: () => void
}

/**
 * Props for the {@link NoteChip} component.
 */
type NoteChipProps = {
  /** Whether it is the one picked. */
  isSelected: boolean
  /** The invisible input the chip is built around, and what the chip says. */
  children: ReactNode
}

/**
 * One choice chip, whatever kind of input is hiding inside it. It keeps its width in a row of other controls.
 *
 * The input a chip is built around is invisible, so the label around it carries the input's focus mark.
 */
export function NoteChip({ isSelected, children }: NoteChipProps) {
  // The shape every chip has, and what being the picked one does to it
  return (
    <label
      className={cn(
        'shrink-0 cursor-pointer rounded-full border px-2.5 py-1 text-xs transition-colors',
        'focus-ring-for-input',
        isSelected
          ? 'border-brand/edge-strong bg-brand/tint font-medium text-foreground'
          : 'border-hairline text-muted hover:border-hairline-strong hover:text-foreground'
      )}
    >
      {children}
    </label>
  )
}

/**
 * One choice in a row of chips, backed by a real radio input rather than a button.
 *
 * The input is a genuine radio so the row is one arrow-key group to a keyboard and announces itself as a
 * choice to a screen reader; the visible chip is the label around it.
 */
export function NoteChoiceChip({
  groupName,
  label,
  accessibleLabel,
  isSelected,
  onSelect,
}: NoteChoiceChipProps) {
  return (
    <NoteChip isSelected={isSelected}>
      <input
        type="radio"
        name={groupName}
        className="sr-only"
        checked={isSelected}
        onChange={onSelect}
        aria-label={accessibleLabel}
      />
      {label}
    </NoteChip>
  )
}
