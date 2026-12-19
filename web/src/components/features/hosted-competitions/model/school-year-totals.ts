import type { HostedCompetitionGroup, HostedStats } from './hosted-competition-types'

/**
 * What the finished rounds of one school year left behind, as the rounds list says it.
 */
export type SchoolYearTotals = {
  /** The finished rounds. */
  rounds: number
  /** The problems those rounds set, counted once per level holding its problems. */
  problems: number
  /** The students who talked a problem through with Mathilda in any of them, each counted once. */
  students: number
  /** The problems students talked through with Mathilda, counted once per student and problem. */
  solutions: number
}

/**
 * What {@link schoolYearTotals} is asked for.
 */
export type SchoolYearTotalsOptions = {
  /** The finished rounds of the school year. */
  groups: HostedCompetitionGroup[]
  /** The calendar year the school year starts in. */
  startYear: number
  /** What the server says the finished groups left behind; undefined until it has said. */
  stats: HostedStats | undefined
}

/**
 * What the finished rounds of one school year left behind.
 *
 * The rounds and the problems they set are the groups' own. Who talked and how many problems they talked
 * through are the server's, since only it has the grading to count them by.
 *
 * @param options - The finished rounds, their school year and what the server says about it.
 *
 * @returns The totals, or null while there is nothing to say: no finished round, or no word from the server
 * about the school year.
 */
export function schoolYearTotals({
  groups,
  startYear,
  stats,
}: SchoolYearTotalsOptions): SchoolYearTotals | null {
  // What the server counted for the school year, if it has said
  const year = stats?.schoolYears.find((candidate) => candidate.startYear === startYear)

  // Nothing finished yet, or nothing counted for it
  if (year === undefined || groups.length === 0) {
    return null
  }

  // The rounds, and the problems every level with its problems in place set
  return {
    rounds: groups.length,
    problems: groups.reduce(
      (sum, group) =>
        sum +
        group.problemCount *
          group.competitions.filter((competition) => competition.problemsReady).length,
      0
    ),
    students: year.students,
    solutions: year.solutions,
  }
}
