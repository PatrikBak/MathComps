import type { UserIdentity } from '@/components/features/profile/model/user-identity'
import { assertNever } from '@/components/shared/utils/assert-never'

import { type Grade, type GradeChange, type GradeStanding, IS_FINAL } from './grade-types'

/**
 * Works out the change a click on a mark makes.
 *
 * Clicking the chosen mark again takes it back, and with it the help, which means nothing without a mark. A final
 * grade's mark can be corrected but never taken back. A mark below the help pulls the help down to it, since the
 * help is a part of the mark.
 *
 * @param standing - Where the grade stands.
 * @param mark - The mark clicked.
 *
 * @returns The change, carrying only the fields it moves; null when the click moves nothing.
 */
export function markClickChange(standing: GradeStanding, mark: number): GradeChange | null {
  // What the graders last wrote, none while nobody has given a grade
  const grade = standing.grade

  // The help as it stands, which a grade not yet given holds at none
  const help = grade?.help ?? 0

  // The chosen mark clicked again
  if (grade?.mark === mark) {
    // A final grade keeps its mark
    if (IS_FINAL[standing.kind]) return null

    // Otherwise the mark is taken back along with the help resting on it
    return { mark: { value: null }, ...(help !== 0 && { help: 0 }) }
  }

  // The help, never more than the new mark
  const cappedHelp = Math.min(help, mark)

  // The new mark, with the help only where the mark pulled it down
  return { mark: { value: mark }, ...(cappedHelp !== help && { help: cappedHelp }) }
}

/**
 * Works out the change a click on a help value makes.
 *
 * @param grade - The grade as it stands.
 * @param help - The help value clicked.
 *
 * @returns The change, where clicking the chosen value again takes the help back to none; null when the click
 * moves nothing.
 */
export function helpClickChange(grade: Grade, help: number): GradeChange | null {
  // The chosen value clicked again goes back to none
  const nextHelp = help === grade.help ? 0 : help

  // Nothing to send where the help stays where it is
  return nextHelp === grade.help ? null : { help: nextHelp }
}

/**
 * Lands a change on a grade as the grader makes it, stamped with the grader and the time. The change can make a
 * grade final, and a final grade stays final.
 *
 * @param standing - Where the grade stands.
 * @param change - What changed.
 * @param author - The grader making the change.
 * @param changedAt - When the change was made, as an ISO-8601 string.
 *
 * @returns Where the change leaves the grade.
 */
export function applyGradeChange(
  standing: GradeStanding,
  change: GradeChange,
  author: UserIdentity,
  changedAt: string
): GradeStanding {
  // What the graders last wrote, none while nobody has given a grade
  const written = standing.grade

  // Every field the change carries replaces the one last written, and the change's author and time replace the
  // last writer's
  const grade: Grade = {
    mark: change.mark === undefined ? (written?.mark ?? null) : change.mark.value,
    help: change.help ?? written?.help ?? 0,
    internalComment: change.internalComment ?? written?.internalComment ?? '',
    updatedAt: changedAt,
    updatedBy: author,
  }

  // Made final by the change, which settles the grade whatever stage it was at
  if (change.isFinal === true) return { kind: 'final', grade }

  // Otherwise at the stage it was
  switch (standing.kind) {
    // Still open
    case 'open':
      return { kind: 'open', grade }

    // Final, which it stays
    case 'final':
      return { kind: 'final', grade }

    // Every stage is handled above
    default:
      return assertNever(standing)
  }
}
