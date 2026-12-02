import type { UserIdentity } from '@/components/features/profile/model/user-identity'
import { assertNever } from '@/components/shared/utils/assert-never'

import type { FinalGrade, GradeStanding, OpenGrade } from './grade-types'

/**
 * One grader's hold on one entrant's answer to one problem, which keeps every other grader from taking it too.
 */
export type GradeClaim = {
  /** The grader holding it. */
  holder: UserIdentity
  /** Whether the reader is the one holding it. */
  isOwn: boolean
}

/**
 * Who holds a grade still open to change.
 */
type GradeHold = {
  /** Who holds it to grade; null while nobody does. */
  claim: GradeClaim | null
}

/**
 * An open grade on the board, with whoever holds it.
 */
type OpenGradeCell = OpenGrade & GradeHold

/**
 * Where one entrant's grade on one problem stands on the board: open, with whoever holds it, or final, which nobody
 * holds.
 */
export type GradeCell = OpenGradeCell | FinalGrade

/**
 * Builds a grade's cell on the board.
 *
 * @param standing - Where the grade stands.
 * @param claim - Who holds the grade; null for nobody.
 *
 * @returns The cell: open with the holder, or final, which nobody holds.
 */
export function cellOf(standing: GradeStanding, claim: GradeClaim | null): GradeCell {
  // Which stage the grade is at
  switch (standing.kind) {
    // Open, carrying the claim on it, if any
    case 'open':
      return { ...standing, claim }

    // Final, which nobody holds
    case 'final':
      return standing

    // Every stage is handled above
    default:
      return assertNever(standing)
  }
}

/**
 * Reads where a grade stands off its cell on the board.
 *
 * @param cell - The grade's cell.
 * @returns Where it stands, without whoever holds it.
 */
export function standingOf(cell: GradeCell): GradeStanding {
  // Which stage the grade is at
  switch (cell.kind) {
    // Open, its holder left behind
    case 'open':
      return { kind: 'open', grade: cell.grade }

    // Final, which nobody holds
    case 'final':
      return cell

    // Every stage is handled above
    default:
      return assertNever(cell)
  }
}

/**
 * Reads who holds a grade off its cell on the board.
 *
 * @param cell - The grade's cell.
 * @returns The grader's hold on the grade; null while nobody holds it, as for every final grade.
 */
export function claimOf(cell: GradeCell): GradeClaim | null {
  // Which stage the grade is at
  switch (cell.kind) {
    // Open, carrying the claim on it, if any
    case 'open':
      return cell.claim

    // Final, which nobody holds
    case 'final':
      return null

    // Every stage is handled above
    default:
      return assertNever(cell)
  }
}
