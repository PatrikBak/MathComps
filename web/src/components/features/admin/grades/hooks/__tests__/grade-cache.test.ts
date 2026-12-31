// The grade cache: which cached copies of a grade, and of who holds it, its writers reach and which they leave
// where they are, and where its reader finds a grade.

import { QueryClient } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'

import type { NamedCompetitionTarget } from '@/components/features/defense/model/defense-types'

import { studentConversationsQueryKey } from '../../../conversation/hooks/conversation-cache'
import type { StudentConversations } from '../../../conversation/model/student-conversations'
import type { GradeSummary, GradingBoard } from '../../../grading-board/model/grading-types'
import type { GradeClaim } from '../../model/grade-cell'
import type { GradeProposal, SchemeChange } from '../../model/grade-proposal-types'
import { type Grade, type GradeStanding, type PairIds, UNGRADED } from '../../model/grade-types'
import {
  gradingBoardQueryKey,
  readCachedGrade,
  writeCachedClaim,
  writeCachedGrade,
  writeCachedSchemeSeen,
} from '../grade-cache'

/** The grade written in every case. */
const GRADE: Grade = {
  mark: 5,
  help: 1,
  internalComment: '',
  updatedAt: '2026-09-27T10:00:00Z',
  updatedBy: { id: 'grader', username: 'Grader', email: null },
}

/** The grade written, still a first pass. */
const OPEN: GradeStanding = { kind: 'open', grade: GRADE }

/** Another grader's hold on a grade. */
const CLAIM: GradeClaim = {
  holder: { id: 'other-grader', username: 'Other', email: null },
  isOwn: false,
}

/** The first group's problem as a conversation names it, with everything a reader sees it by. */
const NAMED_PROBLEM: NamedCompetitionTarget = {
  kind: 'problem',
  problemId: 'p1',
  competitionSlug: 'mathilding',
  slug: 'p1',
  source: {
    season: { slug: '1', displayName: 'Season 1', fullName: null },
    startYear: 2026,
    competition: [{ slug: 'mathilding', displayName: 'Mathilding', fullName: null }],
    number: 1,
  },
}

/**
 * Builds one group's board holding two students on one problem, neither graded.
 *
 * @param name - What the group is called, which tells two boards apart.
 * @param problemId - The problem, which sits in this group's round and no other.
 *
 * @returns The board.
 */
function boardOf(name: string, problemId: string): GradingBoard {
  // One competition, two students, the one problem
  return {
    name: { sk: name, cs: name, en: name },
    opensAt: '2026-09-01T00:00:00Z',
    closesAt: '2026-09-14T22:00:00Z',
    clockMinutes: 120,
    competitions: [
      {
        roundId: `${name}-round`,
        category: 'elementary',
        problems: [{ id: problemId, slug: problemId, number: 1 }],
        entrants: [
          {
            user: { id: 'ada', username: 'Ada', email: null },
            countryCode: 'SK',
            grade: { kind: 'highSchool', year: 2 },
            startedAt: '2026-09-10T10:00:00Z',
            finishedAt: null,
            notesCloseAt: '2026-09-10T12:30:00Z',
            finishedAfterSeconds: 600,
          },
          {
            user: { id: 'bruno', username: 'Bruno', email: null },
            countryCode: 'SK',
            grade: { kind: 'highSchool', year: 2 },
            startedAt: '2026-09-10T10:00:00Z',
            finishedAt: null,
            notesCloseAt: '2026-09-10T12:30:00Z',
            finishedAfterSeconds: 900,
          },
        ],
        grades: [
          {
            userId: 'ada',
            problemId,
            conversationCount: 1,
            cell: { kind: 'open', grade: null, claim: null },
          },
          {
            userId: 'bruno',
            problemId,
            conversationCount: 1,
            cell: { kind: 'open', grade: null, claim: null },
          },
        ],
      },
    ],
  }
}

/**
 * Parks one graded student's conversations about the first group's problem in the cache, keyed by the problem
 * named in full rather than by the bare id a grade is written under.
 *
 * @param queryClient - The cache to park them in.
 * @param userId - The student.
 */
function cacheConversations(queryClient: QueryClient, userId: string): void {
  // One conversation, counted toward a grade nobody has given yet
  const conversations: StudentConversations = {
    conversations: [{ id: `${userId}-1`, createdAt: '2026-09-02T10:00:00Z' }],
    grading: {
      countingConversationIds: [`${userId}-1`],
      endedAt: '2026-09-02T12:00:00Z',
      notesCloseAt: '2026-09-02T12:30:00Z',
      standing: UNGRADED,
      selfAssessment: null,
      proposal: null,
    },
  }

  // Kept under the problem carrying everything that names it
  queryClient.setQueryData(studentConversationsQueryKey(userId, NAMED_PROBLEM), conversations)
}

/** The change of a scheme seen in every case. */
const CHANGE: SchemeChange = {
  schemeSince: '2026-09-01T10:00:00Z',
  newerSchemeSince: '2026-09-03T10:00:00Z',
}

/** A change to the same later scheme from an older one. */
const OLDER_SCHEME_CHANGE: SchemeChange = { ...CHANGE, schemeSince: '2026-08-30T10:00:00Z' }

/** A change from the same scheme to a later one still. */
const LATER_SCHEME_CHANGE: SchemeChange = { ...CHANGE, newerSchemeSince: '2026-09-04T10:00:00Z' }

/**
 * Builds a suggestion whose scheme changed since, the change not yet seen.
 *
 * @param change - The change it shows.
 *
 * @returns The suggestion.
 */
function proposalOf(change: SchemeChange): GradeProposal {
  // Nothing suggested beyond the two schemes
  return {
    scheme: { text: 'a', since: change.schemeSince },
    newerScheme: { text: 'b', since: change.newerSchemeSince, isNew: true },
    mark: 0,
    help: 0,
    summary: '',
    theirWork: [],
    examinerHelp: [],
    missing: [],
    needsDecision: null,
    feedbackIdeas: null,
    remarks: [],
  }
}

/**
 * Parks one student's conversations about a problem in the cache, with a suggestion beside them.
 *
 * @param queryClient - The cache to park them in.
 * @param userId - The student.
 * @param problemId - The problem.
 * @param change - The change the suggestion shows.
 */
function cacheProposal(
  queryClient: QueryClient,
  userId: string,
  problemId: string,
  change: SchemeChange
): void {
  // Graded, with the suggestion
  const conversations: StudentConversations = {
    conversations: [],
    grading: {
      countingConversationIds: [],
      endedAt: '2026-09-02T12:00:00Z',
      notesCloseAt: '2026-09-02T12:30:00Z',
      standing: UNGRADED,
      selfAssessment: null,
      proposal: proposalOf(change),
    },
  }

  // Kept under the student and the problem
  queryClient.setQueryData(
    studentConversationsQueryKey(userId, { kind: 'problem', problemId }),
    conversations
  )
}

/**
 * Reads whether the change beside one student's cached suggestion is still new.
 *
 * @param queryClient - The cache.
 * @param userId - The student.
 * @param problemId - The problem.
 *
 * @returns Whether it is new; undefined while no such suggestion is cached.
 */
function isNewFor(
  queryClient: QueryClient,
  userId: string,
  problemId: string
): boolean | undefined {
  // The student's conversations about the problem
  const cached = queryClient.getQueryData<StudentConversations>(
    studentConversationsQueryKey(userId, { kind: 'problem', problemId })
  )

  // The newness of the change beside them
  return cached?.grading?.proposal?.newerScheme?.isNew
}

/**
 * Says whether a student's conversations about a problem are due to be read again.
 *
 * @param queryClient - The cache.
 * @param userId - The student.
 * @param problemId - The problem.
 *
 * @returns Whether the next look reads them again; undefined while nothing caches them.
 */
function isDueForRead(
  queryClient: QueryClient,
  userId: string,
  problemId: string
): boolean | undefined {
  // The entry's standing in the cache
  const state = queryClient.getQueryState(
    studentConversationsQueryKey(userId, { kind: 'problem', problemId })
  )

  // Whether it was marked to be read again
  return state?.isInvalidated
}

/**
 * Reads one grade's summary off a cached board.
 *
 * @param queryClient - The cache.
 * @param groupSlug - The board's group.
 * @param address - Which grade.
 *
 * @returns The summary the board holds; undefined while no such board is cached or it holds no such grade.
 */
function boardSummaryOf(
  queryClient: QueryClient,
  groupSlug: string,
  address: PairIds
): GradeSummary | undefined {
  // The board as it is cached
  const board = queryClient.getQueryData<GradingBoard>(gradingBoardQueryKey(groupSlug))

  // The summary on it for that student and problem
  return board?.competitions[0].grades.find(
    (summary) => summary.userId === address.userId && summary.problemId === address.problemId
  )
}

describe('writeCachedGrade', () => {
  it("reaches the student's conversations and the board holding the grade, and no other grade", () => {
    // Two groups' boards, each over a problem of its own round
    const queryClient = new QueryClient()
    queryClient.setQueryData(gradingBoardQueryKey('first'), boardOf('first', 'p1'))
    queryClient.setQueryData(gradingBoardQueryKey('second'), boardOf('second', 'p2'))

    // Both students' conversations about the first group's problem
    cacheConversations(queryClient, 'ada')
    cacheConversations(queryClient, 'bruno')

    // Ada graded on the first group's problem
    writeCachedGrade(queryClient, { userId: 'ada', problemId: 'p1' }, OPEN)

    // Ada's grade read back where her conversations are kept, whichever way the problem was named there
    expect(readCachedGrade(queryClient, { userId: 'ada', problemId: 'p1' })).toEqual(OPEN)

    // Ada's grade on the first group's board, held by nobody
    expect(boardSummaryOf(queryClient, 'first', { userId: 'ada', problemId: 'p1' })?.cell).toEqual({
      kind: 'open',
      grade: GRADE,
      claim: null,
    })

    // Ada's grade on the second group's problem, left as it was
    expect(
      boardSummaryOf(queryClient, 'second', { userId: 'ada', problemId: 'p2' })?.cell.grade
    ).toBeNull()

    // Bruno's grade on the first group's problem, left as it was where his conversations are kept
    expect(readCachedGrade(queryClient, { userId: 'bruno', problemId: 'p1' })).toEqual(UNGRADED)

    // And left as it was on the first group's board
    expect(
      boardSummaryOf(queryClient, 'first', { userId: 'bruno', problemId: 'p1' })?.cell.grade
    ).toBeNull()
  })
})

describe('writeCachedClaim', () => {
  it('holds the one grade on every board, and keeps a grade written either side of it', () => {
    // Two groups' boards, both over the same problem
    const queryClient = new QueryClient()
    queryClient.setQueryData(gradingBoardQueryKey('first'), boardOf('first', 'p1'))
    queryClient.setQueryData(gradingBoardQueryKey('second'), boardOf('second', 'p1'))

    // Ada graded
    writeCachedGrade(queryClient, { userId: 'ada', problemId: 'p1' }, OPEN)

    // Her grade taken by another grader
    writeCachedClaim(queryClient, { userId: 'ada', problemId: 'p1' }, CLAIM)

    // A later mark for her
    const regraded = { ...GRADE, mark: 6 }

    // Written while she is held
    writeCachedGrade(
      queryClient,
      { userId: 'ada', problemId: 'p1' },
      { kind: 'open', grade: regraded }
    )

    // Her claim and her latest grade side by side on the first board
    expect(boardSummaryOf(queryClient, 'first', { userId: 'ada', problemId: 'p1' })?.cell).toEqual({
      kind: 'open',
      grade: regraded,
      claim: CLAIM,
    })

    // The same on the second board
    expect(boardSummaryOf(queryClient, 'second', { userId: 'ada', problemId: 'p1' })?.cell).toEqual(
      {
        kind: 'open',
        grade: regraded,
        claim: CLAIM,
      }
    )

    // Bruno, still ungraded and held by nobody
    expect(
      boardSummaryOf(queryClient, 'first', { userId: 'bruno', problemId: 'p1' })?.cell
    ).toEqual({ kind: 'open', grade: null, claim: null })
  })

  it('ends with the grade going final', () => {
    // One group's board
    const queryClient = new QueryClient()
    queryClient.setQueryData(gradingBoardQueryKey('first'), boardOf('first', 'p1'))

    // Both students held by another grader
    writeCachedClaim(queryClient, { userId: 'ada', problemId: 'p1' }, CLAIM)
    writeCachedClaim(queryClient, { userId: 'bruno', problemId: 'p1' }, CLAIM)

    // Ada's grade made final
    writeCachedGrade(
      queryClient,
      { userId: 'ada', problemId: 'p1' },
      { kind: 'final', grade: GRADE }
    )

    // Bruno's only marked
    writeCachedGrade(queryClient, { userId: 'bruno', problemId: 'p1' }, OPEN)

    // Ada final, and held by nobody
    expect(boardSummaryOf(queryClient, 'first', { userId: 'ada', problemId: 'p1' })?.cell).toEqual({
      kind: 'final',
      grade: GRADE,
    })

    // Bruno still held
    expect(
      boardSummaryOf(queryClient, 'first', { userId: 'bruno', problemId: 'p1' })?.cell
    ).toEqual({ kind: 'open', grade: GRADE, claim: CLAIM })
  })
})

describe('readCachedGrade', () => {
  it("reads a grade off the board where the student's conversations aren't cached, without its holder", () => {
    // A board on which Ada is graded and held
    const board = boardOf('first', 'p1')
    board.competitions[0].grades[0].cell = { kind: 'open', grade: GRADE, claim: CLAIM }

    // That board alone in the cache, with nobody's conversations cached
    const queryClient = new QueryClient()
    queryClient.setQueryData(gradingBoardQueryKey('first'), board)

    // Ada's grade, read off the board
    expect(readCachedGrade(queryClient, { userId: 'ada', problemId: 'p1' })).toEqual(OPEN)

    // Bruno's, which the board holds as none
    expect(readCachedGrade(queryClient, { userId: 'bruno', problemId: 'p1' })).toEqual(UNGRADED)
  })
})

describe('writeCachedSchemeSeen', () => {
  it('reaches every student showing that change of that problem, and no other change', () => {
    // Two students on one change, two sharing only one of its schemes, and one on another problem
    const queryClient = new QueryClient()
    cacheProposal(queryClient, 'ada', 'p1', CHANGE)
    cacheProposal(queryClient, 'bruno', 'p1', CHANGE)
    cacheProposal(queryClient, 'cyril', 'p1', OLDER_SCHEME_CHANGE)
    cacheProposal(queryClient, 'dana', 'p1', LATER_SCHEME_CHANGE)
    cacheProposal(queryClient, 'ada', 'p2', CHANGE)

    // The change seen on the first problem
    writeCachedSchemeSeen(queryClient, 'p1', CHANGE)

    // No longer new to either student showing it
    expect(isNewFor(queryClient, 'ada', 'p1')).toBe(false)
    expect(isNewFor(queryClient, 'bruno', 'p1')).toBe(false)

    // Still new where either scheme differs, and on the other problem
    expect(isNewFor(queryClient, 'cyril', 'p1')).toBe(true)
    expect(isNewFor(queryClient, 'dana', 'p1')).toBe(true)
    expect(isNewFor(queryClient, 'ada', 'p2')).toBe(true)
  })

  it('leaves every student on that problem to be read again, and nobody on another', () => {
    // One student showing the change, one showing another, and one on another problem
    const queryClient = new QueryClient()
    cacheProposal(queryClient, 'ada', 'p1', CHANGE)
    cacheProposal(queryClient, 'cyril', 'p1', OLDER_SCHEME_CHANGE)
    cacheProposal(queryClient, 'ada', 'p2', CHANGE)

    // The change seen on the first problem
    writeCachedSchemeSeen(queryClient, 'p1', CHANGE)

    // Due for a read, rewritten or not
    expect(isDueForRead(queryClient, 'ada', 'p1')).toBe(true)
    expect(isDueForRead(queryClient, 'cyril', 'p1')).toBe(true)

    // Untouched on the other problem
    expect(isDueForRead(queryClient, 'ada', 'p2')).toBe(false)
  })
})
