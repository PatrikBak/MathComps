import { useTranslations } from 'next-intl'
import { useCallback, useMemo, useState } from 'react'

import type { HostedCompetitionCategory } from '@/components/domain/hosted-competition-category/hosted-competition-category'
import type { SidePanelId } from '@/components/features/conversation-review/hooks/use-conversation-panels'
import { describeUser } from '@/components/features/profile/model/user-identity'
import type { TableSort } from '@/components/shared/utils/table-sort'
import { useAddressSync } from '@/hooks/use-address-sync'
import { useApiQuery } from '@/hooks/use-api-query'
import { useInitialUrlState } from '@/hooks/use-initial-url-state'
import { useSteppedSelection, type UseSteppedSelectionResult } from '@/hooks/use-stepped-selection'
import { cachePolicy } from '@/lib/query-config'
import type { QueryUiState } from '@/lib/query-ui-state'

import type { StudentProblem } from '../../conversation/hooks/use-student-conversations'
import { gradingBoardQueryKey } from '../../grades/hooks/grade-cache'
import { claimOf } from '../../grades/model/grade-cell'
import { pairKey, splitPairKey } from '../../grades/model/grade-types'
import { type EntrantRun, isBoardLive } from '../model/entrant-run'
import {
  type BoardRow,
  buildRows,
  countProgress,
  type GradingProgress,
  indexGrades,
  isBoardGraded,
  type SortBy,
  sortRows,
  walkOrder,
} from '../model/grading-board'
import type { GradeSummary, GradingCompetition, GradingGroup } from '../model/grading-types'
import { fromGradingQuery, toGradingQuery } from '../model/grading-url'
import { fetchGradingBoard } from '../services/grading-service'
import { useEntrantRuns } from './use-entrant-runs'

/** Stands in for any map while there is no competition to fill it. */
const EMPTY_MAP = new Map<string, never>()

/**
 * What {@link useGradingBoard} hands back.
 */
type UseGradingBoardResult = {
  /** The group being graded; null until it has been read. */
  group: GradingGroup | null
  /** The group's competitions; empty until they have been read. */
  competitions: GradingCompetition[]
  /** How many students the group's competitions list, each counted once however many list them. */
  studentCount: number
  /** How reading the group's competitions is going. */
  uiState: QueryUiState
  /** The competition on screen; null while there is none. */
  competition: GradingCompetition | null
  /** Puts another competition on screen, by its category. */
  selectCategory: (category: HostedCompetitionCategory) => void
  /** The rows of the competition on screen, in the order asked for. */
  rows: BoardRow[]
  /** How the rows are ordered. */
  sort: TableSort<SortBy>
  /** Orders the rows as asked. */
  setSort: (sort: TableSort<SortBy>) => void
  /** The grades of the competition on screen, by pair. */
  grades: ReadonlyMap<string, GradeSummary>
  /** Where each entrant of the competition on screen stands on their own run, by user. */
  runs: ReadonlyMap<string, EntrantRun>
  /** How far grading the competition on screen has got. */
  progress: GradingProgress
  /** Which pair is open, and the walk through every pair with a conversation that no other grader holds. */
  selection: UseSteppedSelectionResult
  /** The part the board's own address lands the pair it names on, while that pair is open; null otherwise. */
  landingTabId: SidePanelId | null
  /** The open pair's student and problem; null while none is open or no competition is on screen. */
  studentProblem: StudentProblem | null
}

/**
 * One group's grading board: its competitions, the one on screen laid out entrant by problem, and the walk
 * through every pair with a conversation.
 *
 * The address carries the category on screen and the open pair, so a reload lands back where the grader was and
 * a link can be sent to another. Whatever an address names that the board doesn't hold falls away once the board
 * arrives: a category the group doesn't run, and a pair the competition on screen doesn't walk.
 *
 * While anything on the board can still change on its own, it is read again every little while. Students who
 * write or hand in show up without a reload, and so do what other graders mark and take. The walk steps over a
 * pair another grader holds, though it can still be opened from its cell.
 *
 * @param groupSlug - What addresses the group.
 *
 * @returns The board as described by {@link UseGradingBoardResult}.
 */
export function useGradingBoard(groupSlug: string): UseGradingBoardResult {
  // Profile copy
  const tProfile = useTranslations('profile')

  // The group, its competitions, entrants and grades
  const { data, uiState } = useApiQuery({
    queryKey: gradingBoardQueryKey(groupSlug),
    fetch: (apiCall) => fetchGradingBoard(apiCall, groupSlug),
    // The board is an admin's own read, so it is made as them
    requireAuth: true,
    // Other graders mark the same board, so their marks keep arriving while it is open
    cachePolicy: cachePolicy.live,
    // On a timer only as long as anything on the board can still change: a student still writing, or a grade
    // still open to another grader's mark or claim
    refetchInterval: (query) =>
      query.state.data === undefined ||
      (!isBoardLive(query.state.data, Date.now()) && isBoardGraded(query.state.data))
        ? false
        : cachePolicy.live.refetchInterval(query),
  })

  // The group, once it has arrived
  const group = data ?? null

  // The competitions, none until they arrive
  const competitions = useMemo(() => data?.competitions ?? [], [data])

  // Everybody any competition lists, each once
  const studentCount = useMemo(
    () =>
      new Set(
        competitions.flatMap((candidate) => candidate.entrants.map((entrant) => entrant.user.id))
      ).size,
    [competitions]
  )

  // What the address was asking for when the board opened
  const initialAddress = useInitialUrlState(fromGradingQuery)

  // The category picked; null until one is
  const [selectedCategory, selectCategory] = useState(initialAddress.category)

  // The competition on screen: the one picked, else the first
  const competition =
    competitions.find((candidate) => candidate.category === selectedCategory) ??
    competitions[0] ??
    null

  // A category the group doesn't run falls away
  if (
    competition !== null &&
    selectedCategory !== null &&
    competition.category !== selectedCategory
  ) {
    // Back on the first
    selectCategory(null)
  }

  // How the rows are ordered, kept across competitions
  const [sort, setSort] = useState<TableSort<SortBy>>({ by: 'name', ascending: true })

  // The competition's grades, by pair
  const grades = useMemo(
    () => (competition === null ? EMPTY_MAP : indexGrades(competition)),
    [competition]
  )

  // Where each entrant of the competition on screen stands on their own run
  const runs = useEntrantRuns({ board: data ?? null, competition })

  // The competition's rows, by name
  const rowsByName = useMemo(
    () =>
      competition === null
        ? []
        : buildRows(competition, grades, (user) => describeUser(user, tProfile('defaultUser'))),
    [competition, grades, tProfile]
  )

  // The walk through every pair with a conversation
  const order = useMemo(
    () => (competition === null ? [] : walkOrder(competition, rowsByName, grades)),
    [competition, rowsByName, grades]
  )

  // The pair the address opened on, by its key; null where it named none
  const initialOpenKey =
    initialAddress.open === null
      ? null
      : pairKey(initialAddress.open.userId, initialAddress.open.problemId)

  // A function which tells whether another grader holds a pair
  const isHeldByAnother = useCallback(
    (key: string) => {
      // The pair's cell, where the board lists it
      const cell = grades.get(key)?.cell

      // Who holds the pair, nobody where the board lists no cell for it
      const claim = cell === undefined ? null : claimOf(cell)

      // Held, and not by the reader
      return claim !== null && !claim.isOwn
    },
    [grades]
  )

  // Which pair is open, and the walk from it
  const selection = useSteppedSelection({
    orderedIds: order,
    initialOpenId: initialOpenKey,
    isSkipped: isHeldByAnother,
  })

  // A pair the competition on screen doesn't walk falls away
  if (competition !== null && selection.openId !== null && !order.includes(selection.openId)) {
    // Back to the board
    selection.close()
  }

  // The open pair's ids; null while none is open
  const open = selection.openId === null ? null : splitPairKey(selection.openId)

  // Keep the address saying what is on screen, so a reload comes back to it and it can be handed on
  useAddressSync(toGradingQuery({ category: selectedCategory, open }))

  // The open pair's student, among the entrants of the competition on screen; null while either is missing
  const openStudent =
    open === null
      ? null
      : (competition?.entrants.find((entrant) => entrant.user.id === open.userId)?.user ?? null)

  // The open pair as a student and a problem; null until both are known
  const studentProblem: StudentProblem | null =
    open === null || openStudent === null
      ? null
      : { user: openStudent, target: { kind: 'problem', problemId: open.problemId } }

  // The rows in the order asked for
  const rows = sortRows(rowsByName, sort)

  // How far grading the competition has got
  const progress = countProgress(order, grades)

  // The part the board's own address lands the pair it names on, which holds only while that pair is open
  const landingTabId = selection.openId === initialOpenKey ? initialAddress.tab : null

  // The board, and every way of moving about it
  return {
    group,
    competitions,
    studentCount,
    uiState,
    competition,
    selectCategory,
    rows,
    sort,
    setSort,
    grades,
    runs,
    progress,
    selection,
    landingTabId,
    studentProblem,
  }
}
