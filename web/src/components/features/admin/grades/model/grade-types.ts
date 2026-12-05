import type { UserIdentity } from '@/components/features/profile/model/user-identity'

/**
 * What the graders last wrote for one entrant's grade on one problem.
 */
export type Grade = {
  /** The whole mark; null while none is given. */
  mark: number | null
  /** The part of the mark that came from Mathilda, 0 to the mark. */
  help: number
  /** A comment only graders read. */
  internalComment: string
  /** When it last changed, as an ISO-8601 string. */
  updatedAt: string
  /** The grader who changed it last. */
  updatedBy: UserIdentity
}

/**
 * A grade still a first pass, or one nobody has given yet.
 */
export type OpenGrade = {
  /** Which stage the grade is at. */
  kind: 'open'
  /** What the graders last wrote; null while nobody has given a grade. */
  grade: Grade | null
}

/**
 * A settled grade, which stays final.
 */
export type FinalGrade = {
  /** Which stage the grade is at. */
  kind: 'final'
  /** What the graders last wrote. */
  grade: Grade
}

/**
 * Where one entrant's grade on one problem stands: a first pass, or final.
 */
export type GradeStanding = OpenGrade | FinalGrade

/**
 * Whether a grade is final, by the stage it is at.
 */
export const IS_FINAL: Record<GradeStanding['kind'], boolean> = {
  open: false,
  final: true,
}

/** A grade nobody has given yet. */
export const UNGRADED: OpenGrade = { kind: 'open', grade: null }

/**
 * One entrant's grade on a problem named elsewhere.
 */
export type StudentGrade = {
  /** The entrant. */
  userId: string
  /** Where the grade stands. */
  standing: GradeStanding
}

/**
 * What a student said about their own solution to one problem.
 */
export type SelfAssessment = {
  /** What they said, in their own words. */
  comment: string
  /** When they last changed it, as an ISO-8601 string. */
  updatedAt: string
}

/**
 * A new mark, wrapped so that taking the mark back can be told apart from leaving it alone.
 */
type GradeMarkChange = {
  /** The mark; null to take it back. */
  value: number | null
}

/**
 * A change to one grade, carrying only what changed. A field left out keeps its value, as far as the new mark
 * allows.
 */
export type GradeChange = {
  /** The new mark. */
  mark?: GradeMarkChange
  /** The new part of the mark that came from Mathilda. */
  help?: number
  /** The new comment for graders. */
  internalComment?: string
  /** True to make it final, which it then stays. */
  isFinal?: true
}

/**
 * The score a grade gives.
 * @param grade - The grade; null while none is given.
 * @returns The mark less half the help; null while there is no mark.
 */
export function scoreOf(grade: Grade | null): number | null {
  // Every point Mathilda gave counts half
  return grade === null || grade.mark === null ? null : grade.mark - grade.help / 2
}

/**
 * The ids naming one entrant on one problem, which is what a grade belongs to.
 */
export type PairIds = {
  /** The entrant. */
  userId: string
  /** The problem. */
  problemId: string
}

/** What stands between the two ids of a pair's key, a character neither id holds. */
const PAIR_KEY_SEPARATOR = '|'

/**
 * The key naming one entrant on one problem.
 * @param userId - The entrant.
 * @param problemId - The problem.
 * @returns The key.
 */
export function pairKey(userId: string, problemId: string): string {
  // Both ids, split by the separator
  return `${userId}${PAIR_KEY_SEPARATOR}${problemId}`
}

/**
 * Reads a key {@link pairKey} built back into the ids it was built from.
 * @param key - The key.
 * @returns The entrant's id and the problem's.
 */
export function splitPairKey(key: string): PairIds {
  // Where the entrant's id ends
  const separatorIndex = key.indexOf(PAIR_KEY_SEPARATOR)

  // The ids either side of it
  return { userId: key.slice(0, separatorIndex), problemId: key.slice(separatorIndex + 1) }
}
