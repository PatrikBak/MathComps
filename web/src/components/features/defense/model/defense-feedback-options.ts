import type { Messages } from 'next-intl'

import type { DefenseFailureCategory, DefenseOutcome, DefenseReportCategory } from './defense-types'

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
  tone: 'reportCategories.tone',
  other: 'reportCategories.other',
} satisfies Record<DefenseFailureCategory, ReportCategoryLabelKey>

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
 * The message key naming each thing the examiner can have done for the student, in the order they are offered.
 */
export const OUTCOME_KEYS = {
  foundTheMistake: 'outcomes.foundTheMistake',
  confirmedTheSolution: 'outcomes.confirmedTheSolution',
  notEnoughHelp: 'outcomes.notEnoughHelp',
  wasOff: 'outcomes.wasOff',
  somethingElse: 'outcomes.somethingElse',
} satisfies Record<DefenseOutcome, OutcomeLabelKey>
