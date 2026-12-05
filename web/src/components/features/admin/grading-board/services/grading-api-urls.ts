import { buildApiUrl } from '@/components/shared/utils/url-utils'

import { getGradeUrl, GRADING_PATH } from '../../grades/services/grade-api-urls'

/**
 * Builds the URL for reading everything grading one group starts from.
 *
 * @param groupSlug - What addresses the group.
 * @returns The board URL.
 */
export function getGradingBoardUrl(groupSlug: string): string {
  // The group's own board
  return buildApiUrl(`${GRADING_PATH}/groups/${encodeURIComponent(groupSlug)}`)
}

/**
 * Builds the URL of a grader's hold on one entrant's grade on one problem.
 *
 * @param problemId - The problem.
 * @param userId - The entrant.
 * @returns The claim's URL.
 */
export function getGradeClaimUrl(problemId: string, userId: string): string {
  // The grade's own URL, with its claim under it
  return `${getGradeUrl(problemId, userId)}/claim`
}
