import type {
  HostedCompetitionCategory,
  StudentBackground,
} from '@/components/features/hosted-competitions/model/hosted-competition-types'
import type { UserIdentity } from '@/components/features/profile/model/user-identity'
import type { LocalizedString } from '@/i18n/i18n'

import type { Grade } from '../../grades/model/grade-types'

/**
 * One problem of a competition being graded.
 */
export type GradingProblem = {
  /** Stable identifier. */
  id: string
  /** Its slug. */
  slug: string
  /** Its 1-based position in the competition. */
  number: number
}

/**
 * One entrant of a competition being graded.
 */
export type GradingEntrant = {
  /** Who they are. */
  user: UserIdentity
  /** When their clock started, as an ISO-8601 string. */
  startedAt: string
  /** When they closed the entry themselves, as an ISO-8601 string; null while they have not. */
  finishedAt: string | null
  /** When they can no longer comment on their own solutions, as an ISO-8601 string. */
  notesCloseAt: string
  /**
   * The sum, over the competition's problems, of how far into their own clock they last wrote about each one while
   * their entry counted, in seconds.
   */
  finishedAfterSeconds: number
} & StudentBackground

/**
 * One entrant's grade on one problem, with how many conversations it is read from.
 */
export type GradeSummary = {
  /** The entrant. */
  userId: string
  /** The problem. */
  problemId: string
  /** How many conversations the entrant held about the problem while their entry counted. */
  conversationCount: number
  /** Where it stands; null while nobody has given one. */
  grade: Grade | null
  /** Who holds it to grade; null while nobody does. */
  claim: GradeClaim | null
}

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
 * One competition of a group, with its entrants and their grade on every problem.
 */
export type GradingCompetition = {
  /** The round that is the competition. */
  roundId: string
  /**
   * Which level it runs at, or null for a group's sole competition, which needs no level to tell it
   * apart.
   */
  category: HostedCompetitionCategory | null
  /** Its problems in order. */
  problems: GradingProblem[]
  /** Everyone graded in it who spoke about any of its problems while their entry counted. */
  entrants: GradingEntrant[]
  /** Every entrant's grade on every problem. */
  grades: GradeSummary[]
}

/**
 * The group being graded: what it is called, when it took entries, and how long each entrant's clock runs.
 */
export type GradingGroup = {
  /** What a heading calls the group, in every language the site is read in. */
  name: LocalizedString
  /** When the group started taking entries, as an ISO-8601 string. */
  opensAt: string
  /** When it stopped, as an ISO-8601 string. */
  closesAt: string
  /** How long an entrant's own clock runs once they enter, in minutes. */
  clockMinutes: number
}

/**
 * Everything grading one group starts from: which group it is, and each of its competitions.
 */
export type GradingBoard = GradingGroup & {
  /** Its competitions, in the order it sets the categories out. */
  competitions: GradingCompetition[]
}
