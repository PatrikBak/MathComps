import type { QueryClient, QueryKey } from '@tanstack/react-query'

import { dropReadsInFlight } from '@/lib/query-config'

import { studentConversationsQueryKey } from '../../conversation/hooks/conversation-cache'
import type { StudentConversations } from '../../conversation/model/student-conversations'
import type {
  GradeClaim,
  GradeSummary,
  GradingBoard,
} from '../../grading-board/model/grading-types'
import type { Grade, PairIds } from '../model/grade-types'

/** The prefix every group's board hangs off, so one call can match all of them. */
const BOARD_QUERY_KEY = ['adminGrading', 'board'] as const

/**
 * Builds the query key for one group's board.
 *
 * @param groupSlug - What addresses the group.
 * @returns The query key.
 */
export function gradingBoardQueryKey(groupSlug: string): QueryKey {
  // One board per group
  return [...BOARD_QUERY_KEY, groupSlug] as const
}

/** The key every write landing on the boards is filed under, so the last of them to settle can be told. */
export const BOARD_WRITE_KEY = ['adminGrading', 'boardWrite'] as const

/**
 * Reads every board on screen again once the last write to them still out settles. Each write drops any board read
 * still out and starts the boards' own wait over, so without this read a grader working steadily sees nobody
 * else's work.
 *
 * @param queryClient - The cache.
 */
export function refreshBoardsOnceSettled(queryClient: QueryClient): void {
  // Another write still out reads the boards once it settles; the count still takes in the one settling now
  if (queryClient.isMutating({ mutationKey: BOARD_WRITE_KEY }) > 1) return

  // Every group's board, read again wherever one is on screen
  void queryClient.invalidateQueries({ queryKey: BOARD_QUERY_KEY })
}

/**
 * Builds the key of the student's conversations about the problem, which carry their grade on it.
 *
 * @param address - Which grade.
 * @returns The query key.
 */
function studentConversationsKeyOf(address: PairIds): QueryKey {
  // A graded problem is always an archive one
  return studentConversationsQueryKey(address.userId, {
    kind: 'problem',
    problemId: address.problemId,
  })
}

/**
 * Reads one grade wherever it is cached: beside the student's conversations about the problem, else on any board
 * that holds it.
 *
 * @param queryClient - The cache.
 * @param address - Which grade.
 * @returns The grade; null while none is given, and while nothing holds it.
 */
export function readCachedGrade(queryClient: QueryClient, address: PairIds): Grade | null {
  // The student's conversations about the problem, with the grading beside them
  const cached = queryClient.getQueryData<StudentConversations>(studentConversationsKeyOf(address))

  // The grade as they hold it, where they are cached and graded
  if (cached?.grading != null) return cached.grading.grade

  // Otherwise the grade as a cached board lists it
  return (
    queryClient
      .getQueriesData<GradingBoard>({ queryKey: BOARD_QUERY_KEY })
      .flatMap(([, board]) => board?.competitions ?? [])
      .flatMap((competition) => competition.grades)
      .find((summary) => isSummaryOf(summary, address))?.grade ?? null
  )
}

/**
 * Rewrites one grade wherever it is cached: beside the student's conversations about the problem, and on every
 * board that holds it. A final grade is nobody's to hold, so writing one ends any claim on it.
 *
 * @param queryClient - The cache.
 * @param address - Which grade.
 * @param grade - What the grade now says; null for none given.
 */
export function writeCachedGrade(
  queryClient: QueryClient,
  address: PairIds,
  grade: Grade | null
): void {
  // Where the student's conversations are cached
  const conversationsKey = studentConversationsKeyOf(address)

  // No read of the conversations that left before this write lands over it
  dropReadsInFlight(queryClient, conversationsKey)

  // The grading beside the student's conversations, where there is one to rewrite
  queryClient.setQueryData<StudentConversations>(conversationsKey, (cached) =>
    // Nothing to rewrite while they aren't cached, or while nobody grades them
    cached?.grading == null ? cached : { ...cached, grading: { ...cached.grading, grade } }
  )

  // The grade on every board holding it, held by nobody once it is final
  rewriteCachedSummaries(queryClient, (summary) =>
    isSummaryOf(summary, address)
      ? { ...summary, grade, claim: grade?.isFinal === true ? null : summary.claim }
      : summary
  )
}

/**
 * Rewrites who holds one grade on every cached board that holds it.
 *
 * @param queryClient - The cache.
 * @param address - Which grade.
 * @param claim - Who now holds it; null for nobody.
 */
export function writeCachedClaim(
  queryClient: QueryClient,
  address: PairIds,
  claim: GradeClaim | null
): void {
  // The claim on every board holding the grade
  rewriteCachedSummaries(queryClient, (summary) =>
    isSummaryOf(summary, address) ? { ...summary, claim } : summary
  )
}

/**
 * Says whether a summary is the one grade asked about.
 *
 * @param summary - A grade's summary on a board.
 * @param address - Which grade.
 *
 * @returns Whether the summary belongs to that entrant on that problem.
 */
function isSummaryOf(summary: GradeSummary, address: PairIds): boolean {
  // The same entrant on the same problem
  return summary.userId === address.userId && summary.problemId === address.problemId
}

/**
 * Rewrites the grades' summaries on every cached board.
 *
 * @param queryClient - The cache.
 * @param rewrite - What a summary becomes, given what it was.
 */
function rewriteCachedSummaries(
  queryClient: QueryClient,
  rewrite: (summary: GradeSummary) => GradeSummary
): void {
  // No read of the boards that left before this write lands over it
  dropReadsInFlight(queryClient, BOARD_QUERY_KEY)

  // Every cached board, each summary rewritten
  queryClient.setQueriesData<GradingBoard>({ queryKey: BOARD_QUERY_KEY }, (board) =>
    // Nothing to rewrite while the board isn't cached
    board === undefined
      ? undefined
      : {
          ...board,
          competitions: board.competitions.map((competition) => ({
            ...competition,
            grades: competition.grades.map(rewrite),
          })),
        }
  )
}
