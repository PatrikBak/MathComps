import type { RouteHref } from '@/components/shared/components/AppLink'
import { ROUTES } from '@/i18n/i18n'

/**
 * The query parameter holding the slug of the one problem the archive shows alone.
 */
export const PROBLEM_ID_PARAM = 'id'

/**
 * Builds the frontend URL for the problems page with optional query parameters.
 * If queryString is empty, returns the base problems URL without a query string.
 *
 * @param queryString - Optional query string with filters (without leading '?')
 * @returns The frontend URL path to the problems page, with or without query parameters
 */
export function getProblemsPageUrl(queryString?: string): string {
  return queryString ? `${ROUTES.PROBLEMS}?${queryString}` : ROUTES.PROBLEMS
}

/**
 * Checks if the URL contains a problem ID parameter.
 *
 * @param searchParams - The URL search parameters to check
 * @returns True if the URL contains a problem ID parameter, false otherwise
 */
export function hasProblemId(searchParams: URLSearchParams): boolean {
  // Present in the URL, and not empty
  return (searchParams.get(PROBLEM_ID_PARAM) ?? '') !== ''
}

/**
 * Builds the link to one problem, which the archive then shows alone.
 *
 * @param slug - The problem's slug.
 *
 * @returns The href naming the problem.
 */
export function archiveProblemHref(slug: string): RouteHref {
  // The archive's route, the problem named in its query
  return { pathname: ROUTES.PROBLEMS, query: { [PROBLEM_ID_PARAM]: slug } }
}
