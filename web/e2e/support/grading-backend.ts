import type { Page } from '@playwright/test'

import type { StudentGrading } from '@/components/features/admin/conversation/model/student-conversations'
import {
  cellOf,
  claimOf,
  type GradeClaim,
  standingOf,
} from '@/components/features/admin/grades/model/grade-cell'
import type {
  GradeScheme,
  SchemeChange,
} from '@/components/features/admin/grades/model/grade-proposal-types'
import {
  type GradeChange,
  type GradeStanding,
  IS_FINAL,
  pairKey,
} from '@/components/features/admin/grades/model/grade-types'
import type {
  GradeSummary,
  GradingBoard,
  GradingCompetition,
  GradingEntrant,
} from '@/components/features/admin/grading-board/model/grading-types'
import type { ConversationDetail } from '@/components/features/conversation-review/model/conversation-detail'

import { createAnswerGate } from './answer-gate'
import { BACKEND_ORIGIN, refuse } from './backend-routes'
import { type ConversationBackend, installConversationBackend } from './conversation-backend'
import { partlyReadConversationOf, unbrokenConversationOf } from './conversation-review'
import {
  BOARD,
  conversationsOf,
  GRADER,
  PRE_GRADED,
  PROPOSAL,
  UNGRADED_CELL,
} from './grading-fixture'

/**
 * One change the page sent, and which grade it was sent to.
 */
type SentChange = {
  /** The student and problem, as `user|problem`. */
  pair: string
  /** What the page sent. */
  change: GradeChange
}

/**
 * One request the page sent to make several grades on one problem final.
 */
type SentFinal = {
  /** The problem. */
  problemId: string
  /** The students named. */
  userIds: string[]
}

/**
 * The grading backend, held in memory, and what the page has asked of it.
 */
type GradingBackend = ConversationBackend & {
  /** Every change sent so far, oldest first. */
  changes: () => SentChange[]
  /** Every request to make grades final sent so far, oldest first. */
  finals: () => SentFinal[]
  /** Keeps every change from here on waiting, until the function handed back lets them through. */
  hold: () => () => void
  /**
   * Puts a student on the board, as writing about one problem for the first time does, marked on it where a mark is
   * given.
   */
  enter: (username: string, problemId: string, mark?: number) => void
  /**
   * Has another grader, named as given, take one student's grade on one problem as the backend lets them, which the
   * page sees once it reads the board again.
   */
  claimAs: (graderName: string, userId: string, problemId: string) => void
  /** Who holds one student's grade on one problem, as the backend has it; null for nobody. */
  claimOf: (userId: string, problemId: string) => GradeClaim | null
}

/**
 * What to vary about the fake.
 */
type GradingBackendOptions = {
  /** Which changes the backend refuses as leaving a grade invalid. Absent while none is. */
  refuses?: (change: GradeChange) => boolean
  /** Whether the backend fails every request to make grades final. Absent while it takes them. */
  failsFinals?: boolean
  /**
   * When students started their clocks, handed in and can no longer comment, by user, in place of the board's own.
   * Absent while those stand.
   */
  clocks?: Readonly<
    Record<string, Pick<GradingEntrant, 'startedAt' | 'finishedAt' | 'notesCloseAt'>>
  >
  /**
   * Whether the group runs its first competition alone, at no level, as a group of one competition does. Absent
   * while it runs every competition of the board at its level.
   */
  soleCompetitionAtNoLevel?: boolean
  /** A conversation made long and read halfway, by its id. Absent while every one is short. */
  longConversationId?: string
  /** The scheme Ada's first problem stands under since the AI's suggestion on it. Absent while there is none. */
  newerScheme?: GradeScheme
  /** A conversation whose student's first answer is one long run with no space, by its id. Absent while none is. */
  unbrokenConversationId?: string
}

/**
 * Lands a change on a grade the way the backend lands one it takes: a lowered mark pulls the help down with it
 * unless the change sets the help too, and taking the mark back clears the help.
 *
 * @param standing - Where the grade stands.
 * @param change - What the page sent.
 *
 * @returns Where the grade now stands.
 */
function applyAsBackend(standing: GradeStanding, change: GradeChange): GradeStanding {
  // What the graders last wrote, none while nobody has given a grade
  const grade = standing.grade

  // The mark the change leaves
  const mark = change.mark === undefined ? (grade?.mark ?? null) : change.mark.value

  // The help, pulled down under a lowered mark and cleared with a mark taken back
  const help = change.help ?? (mark === null ? 0 : Math.min(grade?.help ?? 0, mark))

  // The comment the change leaves
  const internalComment = change.internalComment ?? grade?.internalComment ?? ''

  // A change that leaves an ungraded student ungraded writes nothing
  if (grade === null && mark === null && internalComment === '') return standing

  // What the grade now says
  const written = {
    mark,
    help,
    internalComment,
    updatedAt: '2026-09-27T10:00:00Z',
    updatedBy: GRADER,
  }

  // Final where the change or the grade says so, which only ever stands beside a mark
  return mark !== null && (change.isFinal === true || IS_FINAL[standing.kind])
    ? // Settled
      { kind: 'final', grade: written }
    : // Still open
      { kind: 'open', grade: written }
}

/**
 * Finds the competition a problem belongs to.
 *
 * @param board - The board, as the backend holds it.
 * @param problemId - The problem.
 *
 * @returns The competition; undefined for a problem the board doesn't hold.
 */
function competitionOf(board: GradingBoard, problemId: string): GradingCompetition | undefined {
  // The one competition listing the problem
  return board.competitions.find((candidate) =>
    candidate.problems.some((problem) => problem.id === problemId)
  )
}

/**
 * Reads whether a student's notes on their entry have closed.
 *
 * @param competition - The competition, as the board holds it; undefined for a problem the board doesn't hold.
 * @param userId - The student.
 *
 * @returns Whether the notes have closed; false for a student the competition doesn't list.
 */
function haveNotesClosed(competition: GradingCompetition | undefined, userId: string): boolean {
  // The student, as the competition lists them
  const entrant = competition?.entrants.find((candidate) => candidate.user.id === userId)

  // Closed once the instant is behind the backend's clock
  return entrant !== undefined && Date.parse(entrant.notesCloseAt) <= Date.now()
}

/**
 * Reads where one student stands on the grade for one problem, as the board holds it.
 *
 * @param board - The board, as the backend holds it.
 * @param held - The pair's conversations, oldest first, the ones the entry counted leading.
 * @param userId - The student.
 * @param problemId - The problem.
 * @param newerScheme - The scheme changed to since the suggestion; null where it wasn't.
 * @param seenSchemes - The changes the page's grader has opened, each as {@link schemeChangeKey} names it.
 *
 * @returns The grading, with the conversations the entry counted; null for a pair the board doesn't hold.
 */
function gradingOf(
  board: GradingBoard,
  held: readonly ConversationDetail[],
  userId: string,
  problemId: string,
  newerScheme: GradeScheme | null,
  seenSchemes: ReadonlySet<string>
): StudentGrading | null {
  // The competition the problem belongs to
  const competition = competitionOf(board, problemId)

  // Where the competition holds the grade
  const summary = competition?.grades.find(
    (candidate) => candidate.userId === userId && candidate.problemId === problemId
  )

  // The student, as the competition lists them
  const entrant = competition?.entrants.find((candidate) => candidate.user.id === userId)

  // A pair the board doesn't hold is nobody's to grade
  if (summary === undefined || entrant === undefined) return null

  // Whether this is Ada's first solution, the one with something said about it
  const isAdasFirst = userId === 'ada' && problemId === 'p1'

  // Ada said something about her first solution, and nobody else said anything
  const selfAssessment = isAdasFirst
    ? // What she said
      { comment: 'I think it is complete.', updatedAt: '2026-09-21T11:00:00Z' }
    : // Nothing, from everyone else
      null

  // The grade as it stands, read from the conversations the entry counted
  return {
    countingConversationIds: held
      .slice(0, summary.conversationCount)
      .map((conversation) => conversation.id),
    // Ended after the last turn of every conversation, so none of them stops counting partway
    endedAt: '2026-09-30T00:00:00Z',
    notesCloseAt: entrant.notesCloseAt,
    standing: standingOf(summary.cell),
    selfAssessment,
    // The AI suggests something for that solution alone
    proposal: isAdasFirst
      ? {
          ...PROPOSAL,
          // New to the grader until they have opened the change to it
          newerScheme:
            newerScheme === null
              ? null
              : {
                  ...newerScheme,
                  isNew: !seenSchemes.has(
                    schemeChangeKey(problemId, {
                      schemeSince: PROPOSAL.scheme.since,
                      newerSchemeSince: newerScheme.since,
                    })
                  ),
                },
        }
      : null,
  }
}

/**
 * Names one change of one problem's scheme, as the fake remembers the ones opened.
 *
 * @param problemId - The problem.
 * @param change - The change.
 *
 * @returns The name.
 */
function schemeChangeKey(problemId: string, change: SchemeChange): string {
  // The problem and both its schemes
  return `${problemId}|${change.schemeSince}|${change.newerSchemeSince}`
}

/**
 * Stands in for the grading endpoints of one group: its board, each change to a grade, a problem's grades made
 * final together, a grade taken and released, and everything the conversation dialog reads and writes.
 *
 * @param page - The page to intercept requests on.
 * @param groupSlug - The group the board is served for.
 * @param options - What to vary about the fake.
 *
 * @returns The backend, to watch and to hold.
 */
export async function installGradingBackend(
  page: Page,
  groupSlug: string,
  options: GradingBackendOptions = {}
): Promise<GradingBackend> {
  // The board as the backend holds it, written to by every change it takes
  const board = structuredClone(BOARD)

  // A group of one competition runs only the first, at no level
  if (options.soleCompetitionAtNoLevel === true) {
    board.competitions = [{ ...board.competitions[0], category: null }]
  }

  // Each student's clock where the test sets one, in every competition they entered
  board.competitions.forEach((competition) =>
    competition.entrants.forEach((entrant) =>
      Object.assign(entrant, options.clocks?.[entrant.user.id])
    )
  )

  // Every grade on it, the same objects the board holds so a change lands on both
  const grades = board.competitions.flatMap((competition) => competition.grades)

  // A function which finds one student's grade on one problem among them, undefined where there is nothing to grade:
  // a pair the board doesn't hold, or one the student said nothing about while their entry counted
  const summaryOf = (userId: string, problemId: string) =>
    grades.find(
      (candidate) =>
        candidate.userId === userId &&
        candidate.problemId === problemId &&
        candidate.conversationCount > 0
    )

  // Every conversation the board's students held, by the pair it belongs to
  const conversationsByPair = conversationsOf(board)

  // Every conversation, in one list, the ones asked for made long or given an answer with no space
  const conversations = [...conversationsByPair.values()]
    .flat()
    .map((conversation) =>
      conversation.id === options.longConversationId
        ? partlyReadConversationOf(conversation)
        : conversation
    )
    .map((conversation) =>
      conversation.id === options.unbrokenConversationId
        ? unbrokenConversationOf(conversation)
        : conversation
    )

  // Every change sent, in the order it arrived
  const sent: SentChange[] = []

  // Every request to make grades final, in the order it arrived
  const sentFinals: SentFinal[] = []

  // What a change waits at before it is answered
  const answers = createAnswerGate()

  // The changes of schemes the page's grader has opened, which outlast a reload as a database's rows do
  const seenSchemes = new Set<string>()

  // The board itself
  await page.route(`${BACKEND_ORIGIN}/admin/grading/groups/${groupSlug}`, (route) =>
    route.fulfill({ json: board })
  )

  // What the conversation dialog reads, graded the way the board stands
  const { readMarks } = await installConversationBackend(
    page,
    () => conversations,
    (userId, problemId) =>
      gradingOf(
        board,
        conversationsByPair.get(pairKey(userId, problemId)) ?? [],
        userId,
        problemId,
        options.newerScheme ?? null,
        seenSchemes
      )
  )

  // One change of a problem's scheme, opened
  await page.route(`${BACKEND_ORIGIN}/admin/grading/problems/*/scheme-seen`, (route) => {
    // Which problem, named by the path
    const problemId = new URL(route.request().url()).pathname.split('/').at(-2) ?? ''

    // Remembered, by both its schemes
    seenSchemes.add(schemeChangeKey(problemId, route.request().postDataJSON() as SchemeChange))

    // Answered with nothing
    return route.fulfill({ status: 204 })
  })

  // One grade, changed
  await page.route(`${BACKEND_ORIGIN}/admin/grading/problems/*/students/*`, async (route) => {
    // Which grade, named by the path's problem and student
    const segments = new URL(route.request().url()).pathname.split('/')
    const problemId = segments.at(-3) ?? ''
    const userId = segments.at(-1) ?? ''

    // Where the board holds it
    const summary = summaryOf(userId, problemId)

    // Nothing to grade, answered as not found
    if (summary === undefined) return refuse(route, 404, 'HostedGradeTarget')

    // What the page sent
    const change = route.request().postDataJSON() as GradeChange

    // Recorded as it arrives, so a held change is still seen
    sent.push({ pair: `${userId}|${problemId}`, change })

    // Answered only once whatever holds it lets go
    await answers.passed()

    // A final grade's mark taken back, which the backend refuses
    if (IS_FINAL[summary.cell.kind] && change.mark?.value === null) {
      return refuse(route, 409, 'HostedGradeFinal')
    }

    // A change the backend turns down leaves the grade as it was
    if (options.refuses?.(change) === true) return refuse(route, 400, 'HostedGradeValue')

    // Whether the change makes the grade final
    const isMadeFinal = change.isFinal === true && !IS_FINAL[summary.cell.kind]

    // Made final while the student can still comment, which the backend refuses
    if (isMadeFinal && !haveNotesClosed(competitionOf(board, problemId), userId)) {
      return refuse(route, 409, 'HostedGradeNotesOpen')
    }

    // Where the change leaves the grade
    const standing = applyAsBackend(standingOf(summary.cell), change)

    // Taken, the grade keeping whoever holds it
    summary.cell = cellOf(standing, claimOf(summary.cell))

    // Answered with where the grade now stands
    return route.fulfill({ json: standing })
  })

  // Several grades on one problem, made final together
  await page.route(`${BACKEND_ORIGIN}/admin/grading/problems/*/final`, async (route) => {
    // Which problem, named by the path
    const problemId = new URL(route.request().url()).pathname.split('/').at(-2) ?? ''

    // The students the page named
    const { userIds } = route.request().postDataJSON() as { userIds: string[] }

    // Recorded as it arrives, so a held request is still seen
    sentFinals.push({ problemId, userIds })

    // Answered only once whatever holds it lets go
    await answers.passed()

    // A backend failing it, as with nothing to say why
    if (options.failsFinals === true) return route.fulfill({ status: 500 })

    // The grades the board holds for the students named on the problem
    const named = grades.filter(
      (summary) => summary.problemId === problemId && userIds.includes(summary.userId)
    )

    // The problem's competition
    const competition = competitionOf(board, problemId)

    // Each one carrying a mark whose student's notes have closed made final, the rest left as they stand
    named.forEach((summary) => {
      // What the graders last wrote, none while nobody has given a grade
      const grade = summary.cell.grade

      // Final only beside a mark, once the student can no longer comment
      if (grade?.mark != null && haveNotesClosed(competition, summary.userId)) {
        // Made final, which is nobody's to hold
        summary.cell = { kind: 'final', grade }
      }
    })

    // Answered with where each named student's grade now stands, none for one holding no grade
    return route.fulfill({
      json: named.flatMap((summary) =>
        summary.cell.grade === null
          ? // None, for a student holding no grade
            []
          : // Where the student's grade now stands
            [{ userId: summary.userId, standing: standingOf(summary.cell) }]
      ),
    })
  })

  // One grade, taken by the page's grader or released
  await page.route(`${BACKEND_ORIGIN}/admin/grading/problems/*/students/*/claim`, (route) => {
    // Which grade, named by the path's problem and student
    const segments = new URL(route.request().url()).pathname.split('/')
    const problemId = segments.at(-4) ?? ''
    const userId = segments.at(-2) ?? ''

    // Where the board holds it, undefined where there is nothing to grade
    const summary = summaryOf(userId, problemId)

    // Which way the hold changes
    switch (route.request().method()) {
      // Taken
      case 'PUT':
        // Nothing to grade, answered as not found
        if (summary === undefined) return refuse(route, 404, 'HostedGradeTarget')

        // A final grade, which nobody can take
        if (IS_FINAL[summary.cell.kind]) return refuse(route, 409, 'HostedGradeClaimFinal')

        // Another grader holding it
        if (claimOf(summary.cell)?.isOwn === false) return refuse(route, 409, 'HostedGradeClaimed')

        // Held by the page's grader
        summary.cell = cellOf(summary.cell, { holder: GRADER, isOwn: true })

        // Answered with nothing
        return route.fulfill({ status: 204 })

      // Let go
      case 'DELETE':
        // Another grader holding it, so the release is refused
        if (summary !== undefined && claimOf(summary.cell)?.isOwn === false) {
          return refuse(route, 409, 'HostedGradeClaimed')
        }

        // Held by nobody, wherever there is something to grade
        if (summary !== undefined) summary.cell = cellOf(summary.cell, null)

        // Answered with nothing
        return route.fulfill({ status: 204 })

      // Nothing else is served here
      default:
        return route.fulfill({ status: 405 })
    }
  })

  // A function which snapshots the changes so far, so the list cannot grow underneath an assertion
  const changes = () => [...sent]

  // A function which snapshots the requests to make grades final so far
  const finals = () => [...sentFinals]

  // A function which puts a student on the board with one conversation about the problem, and its mark if given
  const enter = (username: string, problemId: string, mark?: number) => {
    // The competition the problem belongs to
    const competition = competitionOf(board, problemId)

    // Only a problem on the board can be written about
    if (competition === undefined) throw new Error(`No competition holds ${problemId}`)

    // Their id, which the fake spells as the name in lower case
    const userId = username.toLowerCase()

    // The student, from Slovakia in their first year of high school, on the clock since before the group closed
    competition.entrants.push({
      user: { id: userId, username, email: null },
      countryCode: 'SK',
      grade: { kind: 'highSchool', year: 1 },
      startedAt: '2026-09-14T21:00:00Z',
      finishedAt: null,
      notesCloseAt: '2026-09-14T23:30:00Z',
      finishedAfterSeconds: 600,
    })

    // Their grade on every problem, one conversation and the mark given on the one they wrote about
    const summaries = competition.problems.map(
      (problem): GradeSummary => ({
        userId,
        problemId: problem.id,
        conversationCount: problem.id === problemId ? 1 : 0,
        cell:
          problem.id === problemId && mark !== undefined
            ? // Pre-graded with the mark given, on the problem they wrote about
              { kind: 'open', grade: { ...PRE_GRADED, mark }, claim: null }
            : // Ungraded everywhere else
              UNGRADED_CELL,
      })
    )

    // On the board
    competition.grades.push(...summaries)

    // Among the grades a change lands on
    grades.push(...summaries)
  }

  // A function which has another grader take one student's grade on one problem
  const claimAs = (graderName: string, userId: string, problemId: string) => {
    // Where the board holds the grade
    const summary = summaryOf(userId, problemId)

    // Only a pair with something to grade can be taken
    if (summary === undefined) throw new Error(`Nothing to grade for ${userId} on ${problemId}`)

    // A final grade, or one somebody already holds, can't be taken either
    if (IS_FINAL[summary.cell.kind] || claimOf(summary.cell) !== null) {
      throw new Error(`The grade for ${userId} on ${problemId} cannot be taken`)
    }

    // Held by the other grader, whose id the fake spells as the name in lower case
    summary.cell = cellOf(summary.cell, {
      holder: { id: graderName.toLowerCase(), username: graderName, email: null },
      isOwn: false,
    })
  }

  // A function which reads who holds one student's grade on one problem
  const claimAt = (userId: string, problemId: string) => {
    // Where the board holds the grade, undefined where there is nothing to grade
    const summary = summaryOf(userId, problemId)

    // Who holds the grade, nobody where there is nothing to grade
    return summary === undefined ? null : claimOf(summary.cell)
  }

  // The backend, to watch, to hold and to add to
  return { changes, finals, hold: answers.hold, readMarks, enter, claimAs, claimOf: claimAt }
}
