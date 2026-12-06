import type { ProblemCardView } from '../types/problem-card-types'

/**
 * Whether a problem's card in each view carries what can be done to the problem, its authors, what it is filed
 * under and the rows under its statement, beside the problem's name and the statement.
 */
export const PROBLEM_CARD_HAS_DETAILS: Record<ProblemCardView, boolean> = {
  full: true,
  compact: false,
}
