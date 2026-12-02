import { describe, expect, it } from 'vitest'

import type { GradeCell } from '../../../grades/model/grade-cell'
import type { EntrantRun } from '../entrant-run'
import {
  type BoardRow,
  buildRows,
  columnFinality,
  countProgress,
  indexGrades,
  isBoardGraded,
  rankOf,
  sortRows,
  walkOrder,
} from '../grading-board'
import type { GradeSummary, GradingBoard, GradingCompetition } from '../grading-types'

/** The grader every grade here was last changed by. */
const GRADER = { id: 'grader', username: 'Grader', email: null }

/**
 * Builds the board's cell for a grade with a mark, held by nobody.
 * @param mark - The mark.
 * @param help - How much of the mark came from Mathilda.
 * @param isFinal - Whether the grade is final.
 * @returns The cell.
 */
function markedCellOf(mark: number, help: number, isFinal: boolean): GradeCell {
  // A grade last changed by the one grader
  const grade = {
    mark,
    help,
    internalComment: '',
    updatedAt: '2026-09-27T10:00:00Z',
    updatedBy: GRADER,
  }

  // Final, or open with nobody holding it
  return isFinal ? { kind: 'final', grade } : { kind: 'open', grade, claim: null }
}

/**
 * Builds one entrant's grade on one problem.
 * @param userId - The entrant.
 * @param problemId - The problem.
 * @param conversationCount - How many conversations the entrant held about the problem.
 * @param cell - The grade's cell; null while nobody has given one.
 * @returns The summary.
 */
function summaryOf(
  userId: string,
  problemId: string,
  conversationCount: number,
  cell: GradeCell | null
): GradeSummary {
  // The summary, ungraded and held by nobody where no cell is given
  return {
    userId,
    problemId,
    conversationCount,
    cell: cell ?? { kind: 'open', grade: null, claim: null },
  }
}

/**
 * Two problems, and an entrant of each kind: one graded final on both, one pre-graded with half points, and one not
 * graded yet.
 */
const COMPETITION: GradingCompetition = {
  roundId: 'round',
  category: 'elementary',
  problems: [
    { id: 'p1', slug: 'p-1', number: 1 },
    { id: 'p2', slug: 'p-2', number: 2 },
  ],
  entrants: [
    {
      user: { id: 'zora', username: 'Zora', email: null },
      countryCode: 'SK',
      grade: { kind: 'highSchool', year: 2 },
      startedAt: '2026-09-10T08:00:00Z',
      finishedAt: null,
      notesCloseAt: '2026-09-10T11:30:00Z',
      finishedAfterSeconds: 2400,
    },
    {
      user: { id: 'adam', username: 'Adam', email: null },
      countryCode: 'SK',
      grade: { kind: 'highSchool', year: 2 },
      startedAt: '2026-09-10T08:00:00Z',
      finishedAt: null,
      notesCloseAt: '2026-09-10T11:30:00Z',
      finishedAfterSeconds: 600,
    },
    {
      user: { id: 'emil', username: 'Emil', email: null },
      countryCode: 'SK',
      grade: { kind: 'highSchool', year: 2 },
      startedAt: '2026-09-10T08:00:00Z',
      finishedAt: null,
      notesCloseAt: '2026-09-10T11:30:00Z',
      finishedAfterSeconds: 1200,
    },
  ],
  grades: [
    summaryOf('zora', 'p1', 1, markedCellOf(6, 0, true)),
    summaryOf('zora', 'p2', 2, markedCellOf(3, 0, true)),
    summaryOf('adam', 'p1', 1, markedCellOf(6, 1, false)),
    summaryOf('adam', 'p2', 0, null),
    summaryOf('emil', 'p1', 1, null),
    summaryOf('emil', 'p2', 1, null),
  ],
}

/** The competition's grades, by pair. */
const GRADES = indexGrades(COMPETITION)

/** The competition's runs, every one done, by user. */
const DONE_RUNS: ReadonlyMap<string, EntrantRun> = new Map(
  COMPETITION.entrants.map((entrant) => [entrant.user.id, { kind: 'done' }])
)

/** The competition's rows, named by username. */
const ROWS = buildRows(COMPETITION, GRADES, (user) => user.username ?? '')

/**
 * Finds a row by name.
 * @param name - The name.
 * @returns The row; undefined when no row carries the name.
 */
function rowOf(name: string): BoardRow | undefined {
  // The one row carrying that name
  return ROWS.find((row) => row.name === name)
}

describe('buildRows', () => {
  it('sums the scores of what is graded, counting help as half', () => {
    // 6 + 3, and 6 less half of 1
    expect(rowOf('Zora')?.total).toBe(9)
    expect(rowOf('Adam')?.total).toBe(5.5)

    // Nothing graded, so no total rather than a 0
    expect(rowOf('Emil')?.total).toBeNull()
  })

  it('keeps a total of 0 apart from having no total', () => {
    // Zora graded a final 0 on the first problem, and nothing else graded
    const competition = {
      ...COMPETITION,
      grades: [summaryOf('zora', 'p1', 1, markedCellOf(0, 0, true))],
    }

    // Its rows, named by username
    const rows = buildRows(competition, indexGrades(competition), (user) => user.username ?? '')

    // A total of 0, where the others have none
    expect(rows.map((row) => row.total)).toEqual([null, null, 0])
  })

  it('calls a row final only once everything discussed is final', () => {
    // Every problem Zora discussed is final, and the one Adam discussed is still pre-graded
    expect(rowOf('Zora')?.isFinal).toBe(true)
    expect(rowOf('Adam')?.isFinal).toBe(false)
  })
})

describe('rankOf', () => {
  it('breaks a tie by the finishing time, sharing a place only when level on both', () => {
    // Totals of 9 finished at 100 s twice and at 50 s, a 5 finished earliest of all, a 0, and one not in yet that
    // finished before the 0
    const rows = [
      { ...ROWS[0], total: 9, finishedAfterSeconds: 100 },
      { ...ROWS[0], total: 9, finishedAfterSeconds: 100 },
      { ...ROWS[0], total: 9, finishedAfterSeconds: 50 },
      { ...ROWS[0], total: 5, finishedAfterSeconds: 10 },
      { ...ROWS[0], total: 0, finishedAfterSeconds: 20 },
      { ...ROWS[0], total: null, finishedAfterSeconds: 10 },
    ]

    // The earlier 9 first, the two level on both sharing second, the 5 fourth, the 0 fifth, and nobody placed
    // without a total
    expect(rows.map((row) => rankOf(rows, row))).toEqual([2, 2, 1, 4, 5, null])
  })
})

describe('sortRows', () => {
  it('keeps a row without a total last whichever way round', () => {
    // Best first
    const best = sortRows(ROWS, { by: 'total', ascending: false }).map((row) => row.name)

    // Worst first
    const worst = sortRows(ROWS, { by: 'total', ascending: true }).map((row) => row.name)

    // The totals turn round, and the one without a total stays behind them
    expect(best).toEqual(['Zora', 'Adam', 'Emil'])
    expect(worst).toEqual(['Adam', 'Zora', 'Emil'])
  })

  it('puts the earlier finisher ahead on a tie, with names settling a shared place', () => {
    // Three level on the total, Cyril finishing first and the other two level on both
    const rows = [
      { ...ROWS[0], name: 'Adam', total: 9, finishedAfterSeconds: 300 },
      { ...ROWS[0], name: 'Bea', total: 9, finishedAfterSeconds: 300 },
      { ...ROWS[0], name: 'Cyril', total: 9, finishedAfterSeconds: 100 },
    ]

    // Best first
    const best = sortRows(rows, { by: 'total', ascending: false }).map((row) => row.name)

    // Worst first
    const worst = sortRows(rows, { by: 'total', ascending: true }).map((row) => row.name)

    // The earlier finisher ahead, turned round with the totals, and the shared place read by name either way
    expect(best).toEqual(['Cyril', 'Adam', 'Bea'])
    expect(worst).toEqual(['Adam', 'Bea', 'Cyril'])
  })
})

describe('walkOrder', () => {
  it('walks down each problem by name, stopping only where the entrant held a conversation', () => {
    // Problem 1: Adam, Emil and Zora spoke on it; problem 2: Emil and Zora
    expect(walkOrder(COMPETITION, ROWS, GRADES)).toEqual([
      'adam|p1',
      'emil|p1',
      'zora|p1',
      'emil|p2',
      'zora|p2',
    ])
  })
})

describe('countProgress', () => {
  it('counts the pairs carrying a mark, and those final', () => {
    // Three of the five pairs with a conversation carry a mark, two of them final
    expect(countProgress(walkOrder(COMPETITION, ROWS, GRADES), GRADES)).toEqual({
      total: 5,
      graded: 3,
      final: 2,
    })
  })
})

describe('columnFinality', () => {
  it('lists the marks not yet final, counting the pairs without a mark beside them', () => {
    // Adam pre-graded on the first problem, Zora final, Emil not graded
    expect(columnFinality(COMPETITION, 'p1', GRADES, DONE_RUNS)).toEqual({
      kind: 'ready',
      userIds: ['adam'],
      unmarked: 1,
      waiting: 0,
    })
  })

  it('leaves out the marks of entrants who can still write, counting them as waiting', () => {
    // Emil pre-graded on the first problem beside Adam
    const competition = {
      ...COMPETITION,
      grades: COMPETITION.grades.map((summary) =>
        summary.userId === 'emil' && summary.problemId === 'p1'
          ? { ...summary, cell: markedCellOf(4, 0, false) }
          : summary
      ),
    }

    // Adam still able to comment
    const runs = new Map(DONE_RUNS).set('adam', { kind: 'noteOpen', until: '2026-09-10T11:30:00Z' })

    // Emil's mark alone can go final, Adam's waits
    expect(columnFinality(competition, 'p1', indexGrades(competition), runs)).toEqual({
      kind: 'ready',
      userIds: ['emil'],
      unmarked: 0,
      waiting: 1,
    })
  })

  it('is idle while every mark not yet final waits on its entrant', () => {
    // Adam, the one pre-graded on the first problem, still solving
    const runs = new Map(DONE_RUNS).set('adam', { kind: 'solving', until: '2026-09-10T11:00:00Z' })

    // No mark that can go final yet
    expect(columnFinality(COMPETITION, 'p1', GRADES, runs)).toEqual({ kind: 'idle' })
  })

  it('is idle while a pair without a mark sits beside final ones', () => {
    // Zora final on the second problem, Emil not graded
    expect(columnFinality(COMPETITION, 'p2', GRADES, DONE_RUNS)).toEqual({ kind: 'idle' })
  })

  it('is done once every pair with a conversation is final', () => {
    // Emil graded final on the second problem too, Adam never having discussed it
    const competition = {
      ...COMPETITION,
      grades: COMPETITION.grades.map((summary) =>
        summary.userId === 'emil' && summary.problemId === 'p2'
          ? { ...summary, cell: markedCellOf(2, 0, true) }
          : summary
      ),
    }

    // Nothing left to make final
    expect(columnFinality(competition, 'p2', indexGrades(competition), DONE_RUNS)).toEqual({
      kind: 'done',
    })
  })

  it('is idle, not done, where nobody discussed the problem', () => {
    // A third problem nobody held a conversation about
    const competition = {
      ...COMPETITION,
      problems: [...COMPETITION.problems, { id: 'p3', slug: 'p-3', number: 3 }],
      grades: [...COMPETITION.grades, summaryOf('zora', 'p3', 0, null)],
    }

    // Nothing to be final about
    expect(columnFinality(competition, 'p3', indexGrades(competition), DONE_RUNS)).toEqual({
      kind: 'idle',
    })
  })
})

describe('isBoardGraded', () => {
  it('waits on a pair not final in any competition, never on a pair nobody discussed', () => {
    // Every discussed pair final, and Adam's second problem, which he never discussed, ungraded
    const finished: GradingCompetition = {
      ...COMPETITION,
      grades: [
        summaryOf('zora', 'p1', 1, markedCellOf(6, 0, true)),
        summaryOf('adam', 'p1', 1, markedCellOf(6, 1, true)),
        summaryOf('adam', 'p2', 0, null),
      ],
    }

    // A function which builds the group's board around its competitions
    const boardOf = (competitions: GradingCompetition[]): GradingBoard => ({
      name: { sk: 'Kolo', cs: 'Kolo', en: 'Round' },
      opensAt: '2026-09-01T00:00:00Z',
      closesAt: '2026-09-14T22:00:00Z',
      clockMinutes: 120,
      competitions,
    })

    // Graded with only the finished competition on it
    expect(isBoardGraded(boardOf([finished]))).toBe(true)

    // Not graded while a second competition still has pairs to settle
    expect(isBoardGraded(boardOf([finished, COMPETITION]))).toBe(false)
  })
})
