import type { HostedCompetitionCategory } from '@/components/domain/hosted-competition-category/hosted-competition-category'
import type { Locale, LocalizedString } from '@/i18n/i18n'

/**
 * One competition: one problem set, one clock, at one level or at none.
 */
export type HostedCompetition = {
  /**
   * What addresses the competition, in each language it is named in.
   *
   * One name per language the site is read in, any of which addresses it.
   */
  slug: LocalizedString
  /**
   * Which level it runs at, or null for a group's sole competition, which needs no level to tell it
   * apart.
   */
  category: HostedCompetitionCategory | null
  /** The student's entry, or null while they have not taken it. */
  entry: HostedCompetitionEntry | null
  /**
   * Whether the problems are open to this reader without an entry.
   *
   * They open to anybody signed in once the round's embargo has lifted, to everybody once the
   * competition is over, and to a reader who prepares competitions at any time. Before that, the
   * only way to them is to spend the entry, by sitting it or by giving it up to read them.
   */
  problemsPublished: boolean
  /**
   * Whether it holds as many problems as its group announced, and so has a paper to serve at all.
   *
   * A group goes on the site before anybody has picked its problems, so a window can open over a competition
   * still being filled. An entry is spent once, so it cannot be spent on a set nobody has finished writing.
   */
  problemsReady: boolean
}

/**
 * One student on one problem, as the results show it to anybody.
 */
export type ResultCell = NoConversationCell | PendingCell | ScoredCell

/**
 * A problem the student never wrote to Mathilda about, so there is nothing to mark.
 */
type NoConversationCell = {
  /** Marks a problem with nothing to mark. */
  kind: 'none'
}

/**
 * A problem the student wrote about, with no final mark on it yet.
 */
type PendingCell = {
  /** Marks a problem still being marked. */
  kind: 'pending'
}

/**
 * A problem marked for good.
 */
export type ScoredCell = {
  /** Marks a problem with a final mark. */
  kind: 'scored'
  /** The mark less half of what came from Mathilda. */
  score: number
}

/**
 * Who a row of the results belongs to: everything the profile promised would appear in the listing.
 */
export type ResultStudent = {
  /** The permanent name, or null for an account since deleted. */
  username: string | null
  /** The avatar, or null when there is none. */
  avatarUrl: string | null
} & StudentBackground

/**
 * Where a student competes from and where they were in school at a competition.
 */
export type StudentBackground = {
  /** Where they compete from, as an ISO 3166-1 alpha-2 code; null while unsaid. */
  countryCode: string | null
  /** Where they were in school when the round was held. */
  grade: SchoolGrade
}

/**
 * Where a student is in school, counted the Slovak and Czech way: nine years of primary school, then four of
 * high school ending in the maturita.
 */
export type SchoolGrade = PrimarySchoolGrade | HighSchoolGrade | PastHighSchool

/**
 * A year of primary school, or the matching year of an eight-year gymnasium.
 */
type PrimarySchoolGrade = {
  /** Marks a year of primary school. */
  kind: 'primarySchool'
  /** Which one, from 1. */
  year: number
}

/**
 * A year of high school.
 */
type HighSchoolGrade = {
  /** Marks a year of high school. */
  kind: 'highSchool'
  /** Which one, from 1; the fourth ends in the maturita. */
  year: number
}

/**
 * Done with high school.
 */
type PastHighSchool = {
  /** Marks somebody past high school. */
  kind: 'pastHighSchool'
}

/**
 * One student's row of a competition's results.
 */
export type ResultRow = {
  /** Where they stand, ties broken by the rules; null while nothing of theirs is marked for good. */
  place: number | null
  /** Who. */
  student: ResultStudent
  /** Whether the row is the reader's own. */
  isReader: boolean
  /** One per problem, in the set's order. */
  cells: ResultCell[]
}

/**
 * One competition's results, readable once its group has closed by anybody not still sitting it.
 */
export type CompetitionResults = {
  /**
   * Every graded student who argued any of its problems inside their entry, in the order they
   * stand.
   */
  rows: ResultRow[]
}

/**
 * The reader's own result on one problem, once their own entry has ended.
 */
export type ProblemResult = NoConversationResult | PendingResult | FinalResult

/**
 * A problem the reader never wrote to Mathilda about.
 */
type NoConversationResult = {
  /** Marks a problem with nothing to mark. */
  kind: 'none'
}

/**
 * A problem the reader wrote about, with no final mark on it yet.
 */
type PendingResult = {
  /** Marks a problem still being marked. */
  kind: 'pending'
}

/**
 * A problem marked for good, with the conversation about the marking that opens with it.
 */
type FinalResult = {
  /** Marks a problem with a final mark. */
  kind: 'final'
  /** The whole mark. */
  mark: number
  /** The part of it that came from Mathilda. */
  help: number
  /** The conversation with the graders about the mark. */
  conversation: GradeConversation
}

/**
 * The conversation between the graders and one student about one mark.
 */
export type GradeConversation = {
  /** The comment thread it is, `{problemId}:{userId}`. */
  targetId: string
  /** How many messages stand in it. */
  messageCount: number
}

/**
 * One problem's hint ladder, weakest nudge first, in every language the site is read in.
 *
 * Empty for a language nobody wrote one in, a ladder being optional where a statement and a solution are not.
 */
export type LocalizedHints = Record<Locale, string[]>

/**
 * One problem of a competition's set, as an entrant reads it: the statement, and the official solution and the
 * hints towards it once they are no longer competing for it.
 */
export type HostedCompetitionProblem = {
  /** Stable identifier, unique within its competition. */
  id: string
  /** Where it sits in the set, counting from one. */
  position: number
  /** The statement as markdown/math source, in every language the site is read in. */
  statement: LocalizedString
  /**
   * The official solution as markdown/math source, in every language the site is read in; null while the
   * student is still competing here.
   */
  solution: LocalizedString | null
  /**
   * The author's hints, weakest nudge first, in every language the site is read in; null while the student is
   * still competing here, on the same terms as the solution.
   */
  hints: LocalizedHints | null
  /** The conversations the student has held about it, most recently active first. */
  defenses: HostedCompetitionDefenseLine[]
  /**
   * What the student says about their own solution, or null while they have said nothing. One per problem
   * however many conversations they spent arguing it, and revised rather than accumulated.
   */
  selfAssessment: string | null
  /** The longest what they say about it may be, in characters. */
  maxCommentChars: number
  /**
   * The reader's result on it; null until their own entry has ended, and for an entry nobody grades or a reader
   * holding none.
   */
  result: ProblemResult | null
}

/**
 * One conversation a student has held about one problem, as its row on the problem says it.
 *
 * Enough to tell it from the others and no more. What was last said stays out: the most recent line is
 * usually the examiner's challenge, and reading it back on the page would spoil it. How much room is left
 * stays out too, the conversation itself saying so where the student is about to spend it.
 */
type HostedCompetitionDefenseLine = {
  /** The defense session it leads to. */
  sessionId: string
  /** When the student opened it, as an ISO-8601 string. */
  startedAt: string
}

/**
 * One student's single entry into one competition.
 *
 * The times rather than a verdict: a clock runs out with nobody asking the server, so whoever holds an
 * entry can tell where it stands for themselves.
 */
export type HostedCompetitionEntry = SatEntry | ForfeitedEntry

/**
 * An entry the student sat, whether or not its clock has run out.
 */
export type SatEntry = {
  /** The discriminant. */
  kind: 'sat'
  /** When the student entered, which is when their clock started, as an ISO-8601 string. */
  startedAt: string
  /** When the student closed the entry themselves, as an ISO-8601 string; null while they have not. */
  finishedAt: string | null
  /**
   * The student's own row of the results, one cell per problem; null until this entry has ended, and where
   * nobody grades them.
   */
  cells: ResultCell[] | null
}

/**
 * An entry the student gave up to read the problems, so no clock ever ran.
 *
 * Its own member rather than a sat entry with nothing under it: only a sat one belongs in a result.
 */
type ForfeitedEntry = {
  /** The discriminant. */
  kind: 'forfeited'
  /** When the student gave the entry up, as an ISO-8601 string. */
  forfeitedAt: string
}

/**
 * What spending an entry hands back: the entry itself, and the problems it bought.
 *
 * One answer carrying both. The clock starts where the entry is taken, so a student left waiting on a
 * second read for the statements reaches them having already spent some of their own time.
 */
export type SpentEntry = {
  /** The entry as it now stands. */
  entry: HostedCompetitionEntry
  /** The competition's problems, in the order it sets them. */
  problems: HostedCompetitionProblem[]
}

/**
 * One competition and the group it belongs to, which carries the terms it runs on.
 */
export type PendingEntry = {
  /** The group it runs in. */
  group: HostedCompetitionGroup
  /** The competition itself. */
  competition: HostedCompetition
}

/**
 * The batch of competitions that open and close together, one per category or a single one at no
 * level.
 *
 * Usually a month of the program, sometimes something named in its own right, so the name is a field
 * rather than something worked out from the dates.
 */
export type HostedCompetitionGroup = {
  /** Identifies the group. */
  id: string
  /** What addresses the group (e.g. `mc-2026-3`). */
  slug: string
  /** What a heading calls it, in every language the site is read in. */
  name: LocalizedString
  /**
   * What its contest is, in a sentence or two, in every language the site is read in; null for a group whose
   * name says it all, as a month's does.
   */
  description: LocalizedString | null
  /** How many problems each of its competitions asks, announced rather than counted. */
  problemCount: number
  /** How long a student's own clock runs, in minutes. */
  clockMinutes: number
  /** When its competitions start taking entries, as an ISO-8601 string. */
  opensAt: string
  /**
   * When they stop, as an ISO-8601 string; null for a group that never closes, which is what makes it the
   * practice one.
   */
  closesAt: string | null
  /** Its competitions, in the order it sets the categories out. */
  competitions: HostedCompetition[]
}

/**
 * Everything the competitions surface reads.
 */
export type HostedCompetitionsView = {
  /** Every group the program has run, is running, or has announced. */
  groups: HostedCompetitionGroup[]
  /**
   * How long after an entry ends a student may still say something about their own solutions, in minutes.
   *
   * Served rather than held here, so the page offers exactly the window the server keeps.
   */
  noteGraceMinutes: number
  /**
   * Whether this reader prepares competitions, which lets them reach one with nothing standing between
   * them and the problems.
   *
   * A fact about the reader rather than about any group.
   */
  preparesCompetitions: boolean
}

/**
 * What the finished groups of one school year left behind.
 */
type SchoolYearStats = {
  /** The calendar year the school year starts in. */
  startYear: number
  /**
   * The students who held a conversation about a problem inside a graded entry, in any finished group of the
   * year, each counted once however many groups they sat.
   */
  students: number
  /**
   * The problems students wrote about inside a graded entry, counted once per student and problem, marked or
   * not.
   */
  solutions: number
}

/**
 * What the program's finished groups left behind, a school year at a time, and which groups are still being
 * marked.
 */
export type HostedStats = {
  /** Every school year holding a finished group, the newest first. */
  schoolYears: SchoolYearStats[]
  /**
   * The slugs of the finished groups in which some problem a student wrote about still waits on its final mark.
   */
  groupsBeingMarked: string[]
}

/**
 * Whether a student has everything an entry needs of them.
 *
 * A result has to name a student and reach them, so these are asked for before the clock rather than after.
 */
export type EntryReadiness = {
  /** Whether the student has claimed the permanent name their results are published under. */
  hasUsername: boolean
  /** Whether the student has said where they are in school. */
  hasAnsweredGraduation: boolean
  /** Whether the student has an email address on file. */
  hasEmail: boolean
  /** Whether the student has ever accepted the competition rules. */
  hasAcceptedRules: boolean
  /**
   * Whether the student has asked not to be told their profile is unfinished again. It settles what the
   * page says rather than what it allows, so it is no part of being ready.
   */
  hasHiddenProfilePrompt: boolean
}
