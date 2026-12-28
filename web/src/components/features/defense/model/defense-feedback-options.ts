import type { Messages } from 'next-intl'

import { assertNever } from '@/components/shared/utils/assert-never'

import type {
  DefenseFailureCategory,
  DefenseOutcome,
  DefenseReportCategory,
  DefenseTurnComplaint,
  DefenseTurnReport,
  TurnReportKind,
} from './defense-types'

/**
 * Union of the `outcomes.*` message keys, valid inside the `defense` namespace.
 */
type OutcomeLabelKey = `outcomes.${string & keyof Messages['defense']['outcomes']}`

/**
 * Union of the `reportCategories.*` message keys, valid inside the `defense` namespace.
 */
type ReportCategoryLabelKey =
  `reportCategories.${string & keyof Messages['defense']['reportCategories']}`

/**
 * The message key naming each way an examiner reply can go wrong, in the order they are offered.
 */
export const FAILURE_CATEGORY_KEYS = {
  misunderstood: 'reportCategories.misunderstood',
  saidSomethingWrong: 'reportCategories.saidSomethingWrong',
  gaveAway: 'reportCategories.gaveAway',
  missedTheMistake: 'reportCategories.missedTheMistake',
  pointlessQuestion: 'reportCategories.pointlessQuestion',
  tone: 'reportCategories.tone',
  other: 'reportCategories.other',
} satisfies Record<DefenseFailureCategory, ReportCategoryLabelKey>

/**
 * The message key naming each category a report can carry, praise first and then each failure in the order they
 * are offered. The student's own words, so whoever reads a report back reads what they picked.
 */
export const REPORT_CATEGORY_KEYS = {
  praise: 'reportCategories.praise',
  ...FAILURE_CATEGORY_KEYS,
} satisfies Record<DefenseReportCategory, ReportCategoryLabelKey>

/**
 * Whether a category names a way the reply went wrong, as against praising it.
 *
 * @param category - The category to check.
 * @returns True when it names a failure.
 */
export function isFailureCategory(
  category: DefenseReportCategory
): category is DefenseFailureCategory {
  // The failures are exactly the categories carrying a failure's label
  return Object.hasOwn(FAILURE_CATEGORY_KEYS, category)
}

/**
 * Reads which way a student's report on a reply goes.
 *
 * @param report - The report.
 * @returns Praise when it names praise, which stands alone, and a complaint otherwise.
 */
export function reportKindOf(report: DefenseTurnReport): TurnReportKind {
  // Naming praise makes it praise, so a category newer than this code still reads as a complaint
  return report.categories.some((category) => category === 'praise') ? 'praise' : 'failures'
}

/**
 * Reads a student's report on a reply as a complaint.
 *
 * @param report - The report.
 * @returns The complaint, or undefined when the report praises the reply.
 */
export function complaintOf(report: DefenseTurnReport): DefenseTurnComplaint | undefined {
  // Which way the report goes
  const kind = reportKindOf(report)

  // A complaint only when it goes that way
  switch (kind) {
    // Praise is no complaint
    case 'praise':
      return undefined

    // A complaint, carrying every failure it names
    case 'failures':
      return { ...report, categories: report.categories.filter(isFailureCategory) }

    // Every kind is handled above
    default:
      return assertNever(kind)
  }
}

/**
 * The message key naming each thing the examiner can have done for the student, in the order they are offered.
 */
export const OUTCOME_KEYS = {
  foundTheMistake: 'outcomes.foundTheMistake',
  confirmedTheSolution: 'outcomes.confirmedTheSolution',
  notEnoughHelp: 'outcomes.notEnoughHelp',
  wasOff: 'outcomes.wasOff',
  somethingElse: 'outcomes.somethingElse',
} satisfies Record<DefenseOutcome, OutcomeLabelKey>
