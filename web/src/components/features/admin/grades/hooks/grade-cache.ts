import type { QueryClient, QueryKey } from '@tanstack/react-query'

import { dropReadsInFlight } from '@/lib/query-config'

import {
  problemConversationsFilter,
  studentConversationsQueryKey,
} from '../../conversation/hooks/conversation-cache'
import type { StudentConversations } from '../../conversation/model/student-conversations'
import type { GradeSummary, GradingBoard } from '../../grading-board/model/grading-types'
import { cellOf, claimOf, type GradeClaim, standingOf } from '../model/grade-cell'
import type { SchemeChange } from '../model/grade-proposal-types'
import { type GradeStanding, type PairIds, UNGRADED } from '../model/grade-types'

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
 * that lists it.
 *
 * @param queryClient - The cache.
 * @param address - Which grade.
 * @returns Where the grade stands; ungraded while nothing caches it.
 */
export function readCachedGrade(queryClient: QueryClient, address: PairIds): GradeStanding {
  // The student's conversations about the problem, with the grading beside them
  const cached = queryClient.getQueryData<StudentConversations>(studentConversationsKeyOf(address))

  // Where the grade stands beside the student's conversations, where those are cached and graded
  if (cached?.grading != null) return cached.grading.standing

  // Otherwise the grade's cell on whichever cached board lists it
  const cell = queryClient
    .getQueriesData<GradingBoard>({ queryKey: BOARD_QUERY_KEY })
    .flatMap(([, board]) => board?.competitions ?? [])
    .flatMap((competition) => competition.grades)
    .find((summary) => isSummaryOf(summary, address))?.cell

  // Where the grade stands, without whoever holds it; ungraded while no board lists it either
  return cell === undefined ? UNGRADED : standingOf(cell)
}

/**
 * Rewrites one grade wherever it is cached: beside the student's conversations about the problem, and on every
 * board that lists it. An open grade keeps whoever holds it.
 *
 * @param queryClient - The cache.
 * @param address - Which grade.
 * @param standing - Where the grade now stands.
 */
export function writeCachedGrade(
  queryClient: QueryClient,
  address: PairIds,
  standing: GradeStanding
): void {
  // Where the student's conversations are cached
  const conversationsKey = studentConversationsKeyOf(address)

  // No read of the conversations that left before this write lands over it
  dropReadsInFlight(queryClient, conversationsKey)

  // The grading beside the student's conversations, where there is one to rewrite
  queryClient.setQueryData<StudentConversations>(conversationsKey, (cached) =>
    // Nothing to rewrite while they aren't cached, or while nobody grades them
    cached?.grading == null ? cached : { ...cached, grading: { ...cached.grading, standing } }
  )

  // The grade on every board listing it, still held by whoever held it while it stays open
  rewriteCachedSummaries(queryClient, (summary) =>
    isSummaryOf(summary, address)
      ? { ...summary, cell: cellOf(standing, claimOf(summary.cell)) }
      : summary
  )
}

/**
 * Rewrites who holds one grade on every cached board that lists it. A final grade stays as it is.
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
  // The claim on every board listing the grade, where it is open
  rewriteCachedSummaries(queryClient, (summary) =>
    isSummaryOf(summary, address) ? { ...summary, cell: cellOf(summary.cell, claim) } : summary
  )
}

/**
 * Takes the newness off one change of a problem's marking scheme, on every cached suggestion showing that change,
 * whichever student it is for. Every student's conversations about the problem are then due to be read again.
 *
 * @param queryClient - The cache.
 * @param problemId - The problem.
 * @param change - The change the grader has seen.
 */
export function writeCachedSchemeSeen(
  queryClient: QueryClient,
  problemId: string,
  change: SchemeChange
): void {
  // Every student's conversations about the problem
  const conversations = problemConversationsFilter(problemId)

  // Each suggestion showing that change, no longer new
  queryClient.setQueriesData<StudentConversations>(conversations, (cached) => {
    // The suggestion cached beside them, where there is one
    const proposal = cached?.grading?.proposal

    // Nothing to rewrite without a later scheme
    if (cached?.grading == null || proposal?.newerScheme == null) return cached

    // Another change than the one seen
    if (
      proposal.scheme.since !== change.schemeSince ||
      proposal.newerScheme.since !== change.newerSchemeSince
    ) {
      return cached
    }

    // The later scheme, its change no longer new
    const newerScheme = { ...proposal.newerScheme, isNew: false }

    // The conversations, with that scheme beside the suggestion
    return {
      ...cached,
      grading: { ...cached.grading, proposal: { ...proposal, newerScheme } },
    }
  })

  // Each one read again: the rewrite counts it as just read, and a read still out may predate the mark
  void queryClient.invalidateQueries(conversations)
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
