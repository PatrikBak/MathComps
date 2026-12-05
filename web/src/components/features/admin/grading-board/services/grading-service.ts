import type { ApiCaller } from '@/hooks/use-api'
import type { ApiResult } from '@/types/api'

import type { GradingBoard } from '../model/grading-types'
import { getGradeClaimUrl, getGradingBoardUrl } from './grading-api-urls'

/**
 * Reads everything grading one group starts from.
 *
 * @param apiCall - The authenticated API caller.
 * @param groupSlug - What addresses the group.
 * @returns The group's name and dates, and each of its competitions with every entrant on every problem.
 */
export function fetchGradingBoard(
  apiCall: ApiCaller,
  groupSlug: string
): Promise<ApiResult<GradingBoard>> {
  return apiCall<GradingBoard>(() => getGradingBoardUrl(groupSlug))
}

/**
 * Takes one entrant's grade on one problem for the caller to grade, which keeps every other grader from taking it.
 * Taking one the caller already holds changes nothing.
 *
 * @param apiCall - The authenticated API caller.
 * @param problemId - The problem.
 * @param userId - The entrant.
 * @returns Nothing once the caller holds it; a refusal while another grader does, once the grade is final, or
 * while there is nothing to grade.
 */
export function claimGrade(
  apiCall: ApiCaller,
  problemId: string,
  userId: string
): Promise<ApiResult<void>> {
  // The claim, put in place
  return apiCall<void>(() => getGradeClaimUrl(problemId, userId), { method: 'PUT' })
}

/**
 * Releases one entrant's grade on one problem, so another grader can take it. Releasing one nobody holds changes
 * nothing.
 *
 * @param apiCall - The authenticated API caller.
 * @param problemId - The problem.
 * @param userId - The entrant.
 * @returns Nothing once nobody holds it; a refusal while another grader does.
 */
export function releaseGrade(
  apiCall: ApiCaller,
  problemId: string,
  userId: string
): Promise<ApiResult<void>> {
  // The claim, taken away
  return apiCall<void>(() => getGradeClaimUrl(problemId, userId), { method: 'DELETE' })
}
