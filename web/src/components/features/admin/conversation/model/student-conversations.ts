import type {
  AuthorConversation,
  CountingWindow,
} from '@/components/features/conversation-review/model/conversation-detail'

import type { GradeStanding, SelfAssessment } from '../../grades/model/grade-types'

/**
 * Where a student's graded entry stands on one problem.
 */
export type StudentGrading = CountingWindow & {
  /** When the student can no longer comment on their own solutions, as an ISO-8601 string. */
  notesCloseAt: string
  /** Where the grade stands. */
  standing: GradeStanding
  /** What the student said about their own solution; null when they said nothing. */
  selfAssessment: SelfAssessment | null
}

/**
 * Every conversation one student held about one problem, and where their grade on it stands.
 */
export type StudentConversations = {
  /** The conversations, oldest first. */
  conversations: AuthorConversation[]
  /** The grading of the student's entry on the problem; null unless that entry is graded. */
  grading: StudentGrading | null
}
