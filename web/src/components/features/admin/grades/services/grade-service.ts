import type { ApiCaller } from '@/hooks/use-api'
import type { ApiResult } from '@/types/api'

import type { SchemeChange } from '../model/grade-proposal-types'
import type { GradeChange, GradeStanding, StudentGrade } from '../model/grade-types'
import { getGradeUrl, getProblemFinalUrl, getSchemeSeenUrl } from './grade-api-urls'

/**
 * Changes one entrant's grade on one problem.
 *
 * @param apiCall - The authenticated API caller.
 * @param problemId - The problem.
 * @param userId - The entrant.
 * @param change - What changed, and nothing else.
 * @returns Where the grade now stands.
 */
export function updateGrade(
  apiCall: ApiCaller,
  problemId: string,
  userId: string,
  change: GradeChange
): Promise<ApiResult<GradeStanding>> {
  // The change, sent as it is
  return apiCall<GradeStanding>(() => getGradeUrl(problemId, userId), {
    method: 'PATCH',
    body: JSON.stringify(change),
  })
}

/**
 * Makes final every grade on one problem among the entrants named that carries a mark and is not final yet.
 *
 * @param apiCall - The authenticated API caller.
 * @param problemId - The problem.
 * @param userIds - The entrants.
 * @returns Where each of their grades on the problem now stands, leaving out those with none.
 */
export function finalizeGrades(
  apiCall: ApiCaller,
  problemId: string,
  userIds: string[]
): Promise<ApiResult<StudentGrade[]>> {
  // The entrants, in the body
  return apiCall<StudentGrade[]>(() => getProblemFinalUrl(problemId), {
    method: 'POST',
    body: JSON.stringify({ userIds }),
  })
}

/**
 * Counts a change of a problem's marking scheme as seen by the grader.
 *
 * @param apiCall - The authenticated API caller.
 * @param problemId - The problem.
 * @param change - The change.
 * @returns Nothing.
 */
export function markSchemeSeen(
  apiCall: ApiCaller,
  problemId: string,
  change: SchemeChange
): Promise<ApiResult<void>> {
  // The change, named by both its schemes
  return apiCall<void>(() => getSchemeSeenUrl(problemId), {
    method: 'PUT',
    body: JSON.stringify(change),
  })
}
