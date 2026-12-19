import { describe, expect, it } from 'vitest'

import type {
  HostedCompetition,
  HostedCompetitionGroup,
  HostedStats,
} from '../hosted-competition-types'
import { schoolYearTotals } from '../school-year-totals'

/**
 * Builds a competition carrying only what the totals read, which is whether its problems are in place.
 *
 * @param problemsReady - Whether the level holds its problems.
 *
 * @returns The competition.
 */
function competitionOf(problemsReady: boolean): HostedCompetition {
  // A competition with no category and no entry, since only whether its problems are ready is read
  return {
    slug: { sk: 'a-2026', cs: 'a-2026', en: 'a-2026' },
    category: null,
    entry: null,
    problemsPublished: true,
    problemsReady,
  }
}

/**
 * Builds a finished round setting some problems at some levels.
 *
 * @param problemCount - How many problems each level asks.
 * @param levels - How many levels it runs.
 * @param emptyLevels - How many of those levels never got their problems.
 *
 * @returns The round.
 */
function roundOf(problemCount: number, levels: number, emptyLevels = 0): HostedCompetitionGroup {
  // A round whose window is over, with a competition for each level
  return {
    id: `round-${problemCount}-${levels}`,
    slug: `mc-${problemCount}-${levels}`,
    name: { sk: 'Kolo', cs: 'Kolo', en: 'Round' },
    description: null,
    problemCount,
    clockMinutes: 120,
    opensAt: '2026-09-01T08:00:00Z',
    closesAt: '2026-09-15T08:00:00Z',
    competitions: Array.from({ length: levels }, (_unused, level) =>
      competitionOf(level >= emptyLevels)
    ),
  }
}

/** What the server says about two school years. */
const STATS: HostedStats = {
  schoolYears: [
    { startYear: 2026, students: 16, solutions: 108 },
    { startYear: 2025, students: 5, solutions: 12 },
  ],
  groupsBeingMarked: [],
}

describe('schoolYearTotals', () => {
  it('counts the rounds and their problems at every level, and takes the people from the server', () => {
    // Rounds of four problems at three levels, three problems at one level, and five at two levels with one empty
    const totals = schoolYearTotals({
      groups: [roundOf(4, 3), roundOf(3, 1), roundOf(5, 2, 1)],
      startYear: 2026,
      stats: STATS,
    })

    // Three rounds, twenty problems, and the school year's own people
    expect(totals).toEqual({ rounds: 3, problems: 20, students: 16, solutions: 108 })
  })

  it('says nothing while the server has not said, or has nothing for the year, or no round is over', () => {
    // The server has not answered
    expect(
      schoolYearTotals({ groups: [roundOf(4, 3)], startYear: 2026, stats: undefined })
    ).toBeNull()

    // It answered with another school year only
    expect(schoolYearTotals({ groups: [roundOf(4, 3)], startYear: 2027, stats: STATS })).toBeNull()

    // Nothing is over yet
    expect(schoolYearTotals({ groups: [], startYear: 2026, stats: STATS })).toBeNull()
  })
})
