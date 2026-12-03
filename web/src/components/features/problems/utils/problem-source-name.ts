import { formatShortSchoolYear } from '@/components/shared/utils/date-utils'

import type { ProblemSource } from '../types/problem-api-types'

/**
 * The crumbs naming a problem by where it comes from.
 */
export type ProblemSourceCrumbs = {
  /** The school year, then every level of the competition, outermost first. */
  leading: string[]
  /** The problem's number within its competition. */
  number: string
}

/**
 * Splits where a problem comes from into the crumbs naming it.
 *
 * @param source - Where the problem comes from.
 *
 * @returns The crumbs.
 */
export function problemSourceCrumbs(source: ProblemSource): ProblemSourceCrumbs {
  // The school year and the levels, then the number
  return {
    leading: [
      formatShortSchoolYear(source.startYear),
      ...source.competition.map((level) => level.displayName),
    ],
    number: String(source.number),
  }
}

/**
 * A problem's name as one line of text, such as "26/27 › CSMO › A › Domáce kolo › 1".
 *
 * @param source - Where the problem comes from.
 *
 * @returns The name.
 */
export function problemSourceName(source: ProblemSource): string {
  // The crumbs naming the problem
  const { leading, number } = problemSourceCrumbs(source)

  // The crumbs, each pointing to the next
  return [...leading, number].join(' › ')
}
