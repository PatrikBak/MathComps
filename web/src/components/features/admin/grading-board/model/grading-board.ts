import type { StudentBackground } from '@/components/features/hosted-competitions/model/hosted-competition-types'
import type { UserIdentity } from '@/components/features/profile/model/user-identity'
import { assertNever } from '@/components/shared/utils/assert-never'
import type { TableSort } from '@/components/shared/utils/table-sort'

import { IS_FINAL, pairKey, scoreOf } from '../../grades/model/grade-types'
import { type EntrantRun, IS_RUN_LIVE } from './entrant-run'
import { type GradeSummary, type GradingBoard, type GradingCompetition } from './grading-types'

/**
 * Which column the rows are ordered by.
 */
export type SortBy = 'rank' | 'name' | 'total'

/**
 * Which way each column reads when it is first pressed: places from the first, names from A, totals from the best.
 */
export const STARTS_ASCENDING: Record<SortBy, boolean> = {
  rank: true,
  name: true,
  total: false,
}

/**
 * One entrant's row on the board.
 */
export type BoardRow = {
  /** The entrant. */
  user: UserIdentity
  /** What the board calls them. */
  name: string
  /** Their score summed over every problem graded so far; null while none is. */
  total: number | null
  /** Whether they discussed at least one problem, and every one they discussed has a final grade. */
  isFinal: boolean
  /** How far into their own clock they last wrote about each problem, summed, in seconds. */
  finishedAfterSeconds: number
} & StudentBackground

/**
 * How far grading a competition has got.
 */
export type GradingProgress = {
  /** How many pairs have a conversation. */
  total: number
  /** How many pairs with a conversation carry a mark. */
  graded: number
  /** How many pairs with a conversation are final. */
  final: number
}

/**
 * A problem's column holding marks that can be made final.
 */
export type ColumnReady = {
  /** Which state the column is in. */
  kind: 'ready'
  /** The entrants whose mark on the problem is not final yet and who can no longer write. */
  userIds: string[]
  /** How many entrants discussed the problem and carry no mark on it. */
  unmarked: number
  /** How many entrants carry a mark on the problem that is not final yet while they can still write. */
  waiting: number
}

/**
 * A problem's column whose every pair with a conversation is final.
 */
type ColumnDone = {
  /** Which state the column is in. */
  kind: 'done'
}

/**
 * A problem's column with no mark that can be made final, while it still has pairs without one, pairs whose
 * entrant can still write, or nobody discussed it.
 */
type ColumnIdle = {
  /** Which state the column is in. */
  kind: 'idle'
}

/**
 * Where a problem's column stands on being made final.
 */
export type ColumnFinality = ColumnReady | ColumnDone | ColumnIdle

/**
 * Files every entrant's grade on every problem under its {@link pairKey}.
 * @param competition - The competition.
 * @returns The grades, by pair.
 */
export function indexGrades(competition: GradingCompetition): ReadonlyMap<string, GradeSummary> {
  // Each grade under the entrant and problem it belongs to
  return new Map(
    competition.grades.map((summary) => [pairKey(summary.userId, summary.problemId), summary])
  )
}

/**
 * Builds every entrant's row, in the order their names read.
 *
 * @param competition - The competition.
 * @param grades - The competition's grades, by pair.
 * @param nameOf - What the board calls an entrant.
 *
 * @returns The rows, by name.
 */
export function buildRows(
  competition: GradingCompetition,
  grades: ReadonlyMap<string, GradeSummary>,
  nameOf: (user: UserIdentity) => string
): BoardRow[] {
  // One row per entrant
  const rows = competition.entrants.map(({ user, finishedAfterSeconds, countryCode, grade }) => {
    // Their grades, problem by problem, including the problems they never discussed
    const summaries = competition.problems.map((problem) =>
      grades.get(pairKey(user.id, problem.id))
    )

    // The scores of the problems graded so far
    const scores = summaries
      .map((summary) => scoreOf(summary?.cell.grade ?? null))
      .filter((score): score is number => score !== null)

    // The problems they discussed
    const discussed = summaries.filter(
      (summary): summary is GradeSummary => (summary?.conversationCount ?? 0) > 0
    )

    // Nothing graded yet has no total, which a 0 would claim
    const total = scores.length === 0 ? null : scores.reduce((sum, score) => sum + score, 0)

    // Final only once there is something to be final about, and all of it is
    const isFinal =
      discussed.length > 0 && discussed.every((summary) => IS_FINAL[summary.cell.kind])

    // The row
    return { user, name: nameOf(user), total, isFinal, finishedAfterSeconds, countryCode, grade }
  })

  // Read by name
  return rows.sort((first, second) => first.name.localeCompare(second.name))
}

/**
 * Places an entrant by where they stand, sharing a place only with whoever is level on both the total and the
 * finishing time (1, 2, 2, 4).
 *
 * @param rows - Every row.
 * @param row - The row to place.
 *
 * @returns The place; null for an entrant with no mark yet.
 */
export function rankOf(rows: readonly BoardRow[], row: BoardRow): number | null {
  // Unplaced until there is something to place by
  if (row.total === null) return null

  // One more than everybody standing strictly ahead
  return 1 + rows.filter((other) => compareStanding(other, row) < 0).length
}

/**
 * Compares where two rows stand: the better total ahead, the earlier finisher ahead of a row level with it on the
 * total, and every row with a total ahead of one without.
 *
 * @param first - One row.
 * @param second - The other row.
 *
 * @returns Negative when the first row stands ahead, positive when the second one does, zero when they are level.
 */
function compareStanding(first: BoardRow, second: BoardRow): number {
  // A row without a total stands behind every row with one
  if (first.total === null || second.total === null) {
    return (first.total === null ? 1 : 0) - (second.total === null ? 1 : 0)
  }

  // The better total ahead, and the earlier finisher where the totals tie
  return second.total - first.total || first.finishedAfterSeconds - second.finishedAfterSeconds
}

/**
 * Orders the rows as asked. By place or by total, the unplaced stay last either way round, the rest read in the
 * order they stand or its reverse, and names settle a shared place.
 *
 * @param rows - The rows.
 * @param sort - The order asked for.
 *
 * @returns The rows in that order.
 */
export function sortRows(rows: readonly BoardRow[], sort: TableSort<SortBy>): BoardRow[] {
  // Which way round the column reads
  const direction = sort.ascending ? 1 : -1

  // The rows in the order asked for
  return [...rows].sort((first, second) => {
    // Which column decides
    switch (sort.by) {
      // By place, the first place first unless turned round
      case 'rank':
        return compareByStanding(first, second, direction)

      // By name, which every row has
      case 'name':
        return direction * first.name.localeCompare(second.name)

      // By total, the best first unless turned round
      case 'total':
        return compareByStanding(first, second, -direction)

      // Every column is handled above
      default:
        return assertNever(sort.by)
    }
  })
}

/**
 * Compares two rows by where they stand. The rows without a total stay last whichever way round, and names settle
 * a shared place.
 *
 * @param first - One row.
 * @param second - The other row.
 * @param direction - 1 to put the row standing ahead first, -1 to put the one standing behind first.
 *
 * @returns Negative when the first row goes first, positive when the second one does.
 */
function compareByStanding(first: BoardRow, second: BoardRow, direction: number): number {
  // The rows without a total staying last whichever way round
  if (first.total === null || second.total === null) {
    return (first.total === null ? 1 : 0) - (second.total === null ? 1 : 0)
  }

  // Where they stand, and names where two are level
  return direction * compareStanding(first, second) || first.name.localeCompare(second.name)
}

/**
 * Lays out the walk through a competition: problem by problem, down each column in the rows' order, stopping only
 * on pairs with a conversation.
 *
 * @param competition - The competition.
 * @param rows - The competition's rows in name order, which stays put while grading moves the totals.
 * @param grades - The competition's grades, by pair.
 *
 * @returns Every pair to grade, as keys, in walking order.
 */
export function walkOrder(
  competition: GradingCompetition,
  rows: readonly BoardRow[],
  grades: ReadonlyMap<string, GradeSummary>
): string[] {
  // Down each problem's column, skipping the entrants who never discussed it
  return competition.problems.flatMap((problem) =>
    rows
      .map((row) => pairKey(row.user.id, problem.id))
      .filter((key) => (grades.get(key)?.conversationCount ?? 0) > 0)
  )
}

/**
 * Works out where a problem's column stands on being made final. A mark can be made final only once its entrant can
 * no longer write.
 *
 * @param competition - The competition.
 * @param problemId - The problem.
 * @param grades - The competition's grades, by pair.
 * @param runs - Where each entrant stands on their own run, by user.
 *
 * @returns Ready while some mark in the column can be made final, done once every pair with a conversation is
 * final, and idle otherwise.
 */
export function columnFinality(
  competition: GradingCompetition,
  problemId: string,
  grades: ReadonlyMap<string, GradeSummary>,
  runs: ReadonlyMap<string, EntrantRun>
): ColumnFinality {
  // The column's pairs with a conversation
  const discussed = competition.entrants
    .map(({ user }) => grades.get(pairKey(user.id, problemId)))
    .filter((summary): summary is GradeSummary => (summary?.conversationCount ?? 0) > 0)

  // The pairs whose mark isn't final yet
  const notFinal = discussed.filter(
    (summary) => summary.cell.grade?.mark != null && !IS_FINAL[summary.cell.kind]
  )

  // The entrants among them who can no longer write, the only ones whose mark can be made final
  const userIds = notFinal
    .filter((summary) => {
      // Where the entrant stands, which an entrant on the board always has
      const run = runs.get(summary.userId)

      // Done writing
      return run !== undefined && !IS_RUN_LIVE[run.kind]
    })
    .map((summary) => summary.userId)

  // Marks to make final, beside however many pairs carry none and however many still wait on their entrant
  if (userIds.length > 0) {
    return {
      kind: 'ready',
      userIds,
      unmarked: discussed.filter((summary) => summary.cell.grade?.mark == null).length,
      waiting: notFinal.length - userIds.length,
    }
  }

  // Every pair final, once there is a pair to be final
  if (discussed.length > 0 && discussed.every((summary) => IS_FINAL[summary.cell.kind])) {
    return { kind: 'done' }
  }

  // Nothing that can be made final yet
  return { kind: 'idle' }
}

/**
 * Counts how far grading a competition has got.
 *
 * @param order - Every pair to grade, as keys.
 * @param grades - The grades, by pair.
 *
 * @returns The progress, as {@link GradingProgress} counts it.
 */
export function countProgress(
  order: readonly string[],
  grades: ReadonlyMap<string, GradeSummary>
): GradingProgress {
  // The cells of the pairs to grade, where the board lists them
  const cells = order.flatMap((key) => grades.get(key)?.cell ?? [])

  // How many there are, those with a mark, and those settled
  return {
    total: order.length,
    graded: cells.filter((cell) => cell.grade?.mark != null).length,
    final: cells.filter((cell) => IS_FINAL[cell.kind]).length,
  }
}

/**
 * Says whether grading a group is over: every entrant's grade on every problem they discussed is final, across
 * every competition.
 *
 * @param board - The group's board.
 *
 * @returns Whether every pair with a conversation is final; true for a board with none.
 */
export function isBoardGraded(board: GradingBoard): boolean {
  // Every pair nobody discussed, and every one discussed and final
  return board.competitions.every((competition) =>
    competition.grades.every(
      (summary) => summary.conversationCount === 0 || IS_FINAL[summary.cell.kind]
    )
  )
}
