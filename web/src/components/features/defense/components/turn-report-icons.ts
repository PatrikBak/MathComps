import { Flag, type LucideIcon, ThumbsUp } from 'lucide-react'

import type { TurnReportKind } from '../model/defense-types'

/**
 * The icon for each way a student's report on a reply goes.
 */
export const TURN_REPORT_ICONS: Record<TurnReportKind, LucideIcon> = {
  praise: ThumbsUp,
  failures: Flag,
}
