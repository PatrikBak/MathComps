import type { GradeCell } from '@/components/features/admin/grades/model/grade-cell'
import type { GradeProposal } from '@/components/features/admin/grades/model/grade-proposal-types'
import { type Grade, pairKey } from '@/components/features/admin/grades/model/grade-types'
import type { GradingBoard } from '@/components/features/admin/grading-board/model/grading-types'
import type { ConversationDetail } from '@/components/features/conversation-review/model/conversation-detail'

import { wholeConversationOf } from './conversation-review'

/** The page's grader, who stamps every grade the fake writes and holds every claim the page takes. */
export const GRADER = { id: 'grader', username: 'Grader', email: null }

/** What the graders wrote on a grade given before the page opens. */
export const PRE_GRADED: Grade = {
  mark: 4,
  help: 0,
  internalComment: '',
  updatedAt: '2026-09-27T09:00:00Z',
  updatedBy: GRADER,
}

/** A message Mathilda wrote late in Ada's second conversation about her first problem, once it runs long. */
export const LATE_REPLY_ID = 'ada-p1-2-long-39'

/** Ada's second message in her first conversation about her first problem. */
export const FOLLOW_UP_ID = 'ada-p1-1-follow-up'

/**
 * What the AI suggests for Ada's first problem, its links reaching into both conversations her entry counted, the
 * second of them as it reads once it runs long.
 */
export const PROPOSAL: GradeProposal = {
  scheme: { text: 'Two points for the pair.\nOne for the parity.', since: '2026-09-21T01:10:00Z' },
  newerScheme: null,
  mark: 3,
  help: 1,
  summary: 'Finds the pair and leaves the reason for three open.',
  theirWork: [
    {
      points: 2,
      text: 'Shows $a = 17$ and $b = 19$ give 125.',
      turns: [{ conversationId: 'ada-p1-1', turnId: 'ada-p1-1-answer', sequence: 1 }],
    },
  ],
  examinerHelp: [
    {
      points: 1,
      text: 'Three cannot divide the sum.',
      turns: [{ conversationId: 'ada-p1-2', turnId: LATE_REPLY_ID, sequence: 38 }],
    },
  ],
  missing: [
    {
      text: 'Why three cannot divide it.',
      turns: [{ conversationId: 'ada-p1-1', turnId: FOLLOW_UP_ID, sequence: 3 }],
    },
  ],
  needsDecision: 'Could be 4, if the parity step counts.',
  feedbackIdeas: 'The reason for three was all that was left.',
  remarks: [
    {
      turn: { conversationId: 'ada-p1-1', turnId: 'ada-p1-1-reply', sequence: 2 },
      category: 'gaveAway',
      text: 'Gave the direction away.',
    },
  ],
}

/** The board's cell for a grade nobody has given or holds. */
export const UNGRADED_CELL: GradeCell = { kind: 'open', grade: null, claim: null }

/** What the fake's group is called, in English. */
export const GROUP_NAME = 'September round'

/**
 * The board the fake opens on: two competitions, the first with three students on two problems. Ada spoke about
 * her first problem twice while her entry counted and once more after she handed in, has the AI's suggestion on
 * it, and was pre-graded on her second; Bruno was graded final on his first and never spoke about his second;
 * and Cyril is not graded yet. The second competition holds Dora, who spoke about its problem twice, and Ada
 * again, who entered it too and spoke about it once, so four students made five entries. Nobody holds any of
 * their grades to begin with.
 */
export const BOARD: GradingBoard = {
  name: { sk: 'Septembrové kolo', cs: 'Zářijové kolo', en: GROUP_NAME },
  opensAt: '2026-09-01T00:00:00Z',
  closesAt: '2026-09-14T22:00:00Z',
  clockMinutes: 120,
  competitions: [
    {
      roundId: 'elementary-round',
      category: 'elementary',
      problems: [
        { id: 'p1', slug: 'elementary-1', number: 1 },
        { id: 'p2', slug: 'elementary-2', number: 2 },
      ],
      entrants: [
        {
          user: { id: 'ada', username: 'Ada', email: null },
          countryCode: 'SK',
          grade: { kind: 'highSchool', year: 2 },
          startedAt: '2026-09-10T08:00:00Z',
          finishedAt: '2026-09-10T09:00:00Z',
          notesCloseAt: '2026-09-10T09:30:00Z',
          finishedAfterSeconds: 2400,
        },
        {
          user: { id: 'bruno', username: 'Bruno', email: null },
          countryCode: 'CZ',
          grade: { kind: 'primarySchool', year: 8 },
          startedAt: '2026-09-11T08:00:00Z',
          finishedAt: null,
          notesCloseAt: '2026-09-11T10:30:00Z',
          finishedAfterSeconds: 1800,
        },
        {
          user: { id: 'cyril', username: 'Cyril', email: null },
          countryCode: null,
          grade: { kind: 'pastHighSchool' },
          startedAt: '2026-09-12T08:00:00Z',
          finishedAt: null,
          notesCloseAt: '2026-09-12T10:30:00Z',
          finishedAfterSeconds: 3000,
        },
      ],
      grades: [
        { userId: 'ada', problemId: 'p1', conversationCount: 2, cell: UNGRADED_CELL },
        {
          userId: 'ada',
          problemId: 'p2',
          conversationCount: 1,
          cell: { kind: 'open', grade: PRE_GRADED, claim: null },
        },
        {
          userId: 'bruno',
          problemId: 'p1',
          conversationCount: 1,
          cell: { kind: 'final', grade: { ...PRE_GRADED, mark: 6 } },
        },
        { userId: 'bruno', problemId: 'p2', conversationCount: 0, cell: UNGRADED_CELL },
        { userId: 'cyril', problemId: 'p1', conversationCount: 1, cell: UNGRADED_CELL },
        { userId: 'cyril', problemId: 'p2', conversationCount: 1, cell: UNGRADED_CELL },
      ],
    },
    {
      roundId: 'intermediate-round',
      category: 'intermediate',
      problems: [{ id: 'q1', slug: 'intermediate-1', number: 1 }],
      entrants: [
        {
          user: { id: 'ada', username: 'Ada', email: null },
          countryCode: 'SK',
          grade: { kind: 'highSchool', year: 2 },
          startedAt: '2026-09-10T12:00:00Z',
          finishedAt: null,
          notesCloseAt: '2026-09-10T14:30:00Z',
          finishedAfterSeconds: 900,
        },
        {
          user: { id: 'dora', username: 'Dora', email: null },
          countryCode: 'SK',
          grade: { kind: 'highSchool', year: 4 },
          startedAt: '2026-09-13T08:00:00Z',
          finishedAt: null,
          notesCloseAt: '2026-09-13T10:30:00Z',
          finishedAfterSeconds: 1200,
        },
      ],
      grades: [
        { userId: 'ada', problemId: 'q1', conversationCount: 1, cell: UNGRADED_CELL },
        { userId: 'dora', problemId: 'q1', conversationCount: 2, cell: UNGRADED_CELL },
      ],
    },
  ],
}

/** How many conversations each student started about each problem after handing in, by `user|problem`. */
const AFTER_HAND_IN: Record<string, number> = { 'ada|p1': 1 }

/**
 * Builds every conversation the board's students held about its problems: the ones their entries counted, then
 * the ones started after they handed in, oldest first. Each first answer names the student, problem and
 * conversation it belongs to.
 *
 * @param board - The board the students and problems are read off.
 *
 * @returns The conversations, by the pair they belong to.
 */
export function conversationsOf(board: GradingBoard): ReadonlyMap<string, ConversationDetail[]> {
  // Every entrant on every problem of every competition, each with the conversations it holds
  return new Map(
    board.competitions.flatMap((competition) =>
      competition.grades.flatMap((summary): [string, ConversationDetail[]][] => {
        // The student, as the competition names them
        const user = competition.entrants.find(
          (entrant) => entrant.user.id === summary.userId
        )?.user

        // The problem, with its place in the competition
        const problem = competition.problems.find((candidate) => candidate.id === summary.problemId)

        // Nothing to build for a pair the board doesn't name in full
        if (user === undefined || problem === undefined) return []

        // How many conversations the pair holds, those after the hand-in last
        const count = summary.conversationCount + (AFTER_HAND_IN[`${user.id}|${problem.id}`] ?? 0)

        // Each conversation whole, oldest first, its first answer saying whose it is
        const conversations = Array.from({ length: count }, (_unused, index) => {
          // The conversation, held against the archive problem the pair is graded on
          return wholeConversationOf({
            id: `${user.id}-${problem.id}-${index + 1}`,
            user,
            target: {
              kind: 'problem',
              problemId: problem.id,
              competitionSlug: 'mathilding',
              slug: problem.slug,
              source: {
                season: { slug: '1', displayName: 'Season 1', fullName: null },
                startYear: 2026,
                competition: [{ slug: 'mathilding', displayName: 'Mathilding', fullName: null }],
                number: problem.number,
              },
            },
            statement: `The statement of ${problem.id}.`,
            reference: `The reference for ${problem.id}.`,
            answer: `Answer ${index + 1} by ${user.id} on ${problem.id}.`,
            startedAt: `2026-09-2${index + 1}T10:00:00Z`,
          })
        })

        // Held under the pair they belong to
        return [[pairKey(user.id, problem.id), conversations]]
      })
    )
  )
}
