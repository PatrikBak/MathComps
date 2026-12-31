import type { LinkedTurn } from '@/components/features/conversation-review/model/conversation-detail'
import type { DefenseFailureCategory } from '@/components/features/defense/model/defense-types'

/**
 * Something the AI says about a solution, resting on turns of the conversations.
 */
export type ProposalItem = {
  /** What it says, in English. */
  text: string
  /** The turns it rests on, by conversation, oldest first, then by their place in it. */
  turns: LinkedTurn[]
}

/**
 * Something the solution earns points for.
 */
export type EarnedProposalItem = ProposalItem & {
  /** The points it earns. */
  points: number
}

/**
 * Where the AI thinks Mathilda could have done better, about one of her replies.
 */
type ProposalRemark = {
  /** The reply. */
  turn: LinkedTurn
  /** The way it went wrong. */
  category: DefenseFailureCategory
  /** What was wrong with it, in English. */
  text: string
}

/**
 * A marking scheme a problem's solutions were graded by.
 */
export type GradeScheme = {
  /** The scheme, as markdown with math. */
  text: string
  /** When the scheme took this text, as an ISO timestamp. */
  since: string
}

/**
 * The scheme a problem stands under now, where it reads otherwise than the one a suggestion was made by.
 */
export type NewerGradeScheme = GradeScheme & {
  /** Whether the grader has yet to open this change. */
  isNew: boolean
}

/**
 * One change of a problem's marking scheme, named by when each of its two schemes took its text.
 */
export type SchemeChange = {
  /** When the scheme a suggestion was made by took its text, as an ISO timestamp. */
  schemeSince: string
  /** When the problem's later scheme took its text, as an ISO timestamp. */
  newerSchemeSince: string
}

/**
 * What the AI suggests for one student's grade on one problem. The grade itself is a grader's to give.
 */
export type GradeProposal = {
  /** The scheme the suggestion was made by. */
  scheme: GradeScheme
  /** The scheme the problem stands under now, where its text differs from the suggestion's; null otherwise. */
  newerScheme: NewerGradeScheme | null
  /** The mark suggested, the sum of every point. */
  mark: number
  /** The part of the suggested mark that came from Mathilda. */
  help: number
  /** What the solution does, in a few lines. */
  summary: string
  /** What the student earns points for on their own. */
  theirWork: EarnedProposalItem[]
  /** What the student earns points for with Mathilda's help. */
  examinerHelp: EarnedProposalItem[]
  /** What the solution doesn't have. */
  missing: ProposalItem[]
  /** What the grader has to decide, in a sentence or two; null where the AI is sure. */
  needsDecision: string | null
  /** Ideas for what to tell the student; null where there is nothing useful to say. */
  feedbackIdeas: string | null
  /** Where Mathilda could have done better. */
  remarks: ProposalRemark[]
}
