import { FilterX, type LucideIcon } from 'lucide-react'

import { Button } from '@/components/shared/components/Button'
import { CompactPanel, PagePanel } from '@/components/shared/components/StandInPanels'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * Props for the {@link EmptyState} component.
 */
type EmptyStateProps = {
  /** The message saying why the list is empty. */
  message: string
  /** The label of the button leading out of the empty list. */
  actionLabel: string
  /** Leads out of the empty list, such as by clearing the filters. */
  onAction: () => void
  /** The icon above the message. */
  icon?: LucideIcon
  /** True for the panel sized to sit in a column rather than to fill a page. */
  compact?: boolean
}

/**
 * A dashed panel saying why a list is empty, with a button leading out of it.
 */
export function EmptyState({
  message,
  actionLabel,
  onAction,
  icon: Icon = FilterX,
  compact = false,
}: EmptyStateProps) {
  // The dashed panel sized for a column or for a page
  const Panel = compact ? CompactPanel : PagePanel

  // The panel with icon, message, and the way out
  return (
    <Panel>
      <Icon size={compact ? 22 : 40} className={cn('text-muted', !compact && 'mb-3')} />
      <p className={cn('text-muted', compact && 'text-sm')}>{message}</p>
      <Button
        variant="secondary"
        size="sm"
        onClick={onAction}
        className={cn(!compact && 'mt-4')}
        shape={compact ? 'default' : 'pill'}
      >
        {actionLabel}
      </Button>
    </Panel>
  )
}
