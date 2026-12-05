import type { ApiCaller } from '@/hooks/use-api'
import type { ApiResult } from '@/types/api'

import type { GradeChange, GradeStanding, StudentGrade } from '../model/grade-types'
import { getGradeUrl, getProblemFinalUrl } from './grade-api-urls'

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
