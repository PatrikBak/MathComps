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
 * What the AI suggests for one student's grade on one problem. The grade itself is a grader's to give.
 */
export type GradeProposal = {
  /** The marking scheme the problem's solutions were graded by. */
  scheme: string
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
