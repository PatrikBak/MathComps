import { assertNever } from '@/components/shared/utils/assert-never'
import { buildApiUrl } from '@/components/shared/utils/url-utils'

import type { DefenseSessionTarget } from '../model/defense-types'

/**
 * The base path for the defense sessions endpoints.
 */
const SESSIONS_PATH = '/defense/sessions'

/**
 * The base path for the endpoints reading the photos students take of their handwritten work.
 */
const PHOTOS_PATH = '/defense/photos'

/**
 * The base path for the endpoints handing photos taken on a phone over to a composer open elsewhere.
 */
const PHOTO_HANDOFF_PATH = `${PHOTOS_PATH}/handoff`

/**
 * Builds the URL of a route that acts on one defense target. A handout environment goes as query parameters on
 * the base path, and an archive problem as a `problems/<id>` segment under it.
 *
 * @param basePath - The route's base path.
 * @param target - What the route acts on, as the API names it.
 * @returns The route's URL for the target.
 */
function getTargetUrl(basePath: string, target: DefenseSessionTarget): string {
  // Each kind of target is located its own way
  switch (target.kind) {
    // A handout environment is located by its two content ids
    case 'handout':
      return buildApiUrl(basePath, {
        handoutContentId: target.handoutContentId,
        environmentId: target.environmentId,
      })

    // An archive problem is located by its own id
    case 'problem':
      return buildApiUrl(`${basePath}/problems/${encodeURIComponent(target.problemId)}`)

    // Every target is handled above
    default:
      return assertNever(target)
  }
}

/**
 * Builds the URL for reading the examiner's canned lines.
 *
 * @returns The copy URL.
 */
export function getDefenseCopyUrl(): string {
  // The copy endpoint, which needs no account
  return buildApiUrl('/defense/copy')
}

/**
 * Builds the URL for listing the user's own defense sessions against a target.
 *
 * @param target - What the sessions are held against, as the API names it.
 * @returns The list URL.
 */
export function getDefenseSessionsUrl(target: DefenseSessionTarget): string {
  // The list endpoint for the target
  return getTargetUrl(SESSIONS_PATH, target)
}

/**
 * Builds the URL for listing all of the user's defense sessions across every problem.
 *
 * @returns The list URL.
 */
export function getMyDefenseSessionsUrl(): string {
  // The cross-problem list endpoint
  return buildApiUrl(`${SESSIONS_PATH}/mine`)
}

/**
 * Builds the URL for opening a new defense session.
 *
 * @returns The start URL.
 */
export function getStartDefenseUrl(): string {
  // The create endpoint
  return buildApiUrl(SESSIONS_PATH)
}

/**
 * Builds the URL for continuing a defense session with the next turn.
 *
 * @param sessionId - The session to continue.
 * @returns The continue URL.
 */
export function getContinueDefenseUrl(sessionId: string): string {
  // The append-turn endpoint for the session
  return buildApiUrl(`${SESSIONS_PATH}/${encodeURIComponent(sessionId)}/turns`)
}

/**
 * Builds the URL for deleting a defense session.
 *
 * @param sessionId - The session to delete.
 * @returns The delete URL.
 */
export function getDeleteDefenseSessionUrl(sessionId: string): string {
  // The session's own endpoint
  return buildApiUrl(`${SESSIONS_PATH}/${encodeURIComponent(sessionId)}`)
}

/**
 * Builds the URL for rewinding a defense session to an earlier point.
 *
 * @param sessionId - The session to rewind.
 * @returns The rewind URL.
 */
export function getRewindDefenseUrl(sessionId: string): string {
  // The truncate-conversation endpoint for the session
  return buildApiUrl(`${SESSIONS_PATH}/${encodeURIComponent(sessionId)}/rewind`)
}

/**
 * Builds the URL for one examiner reply's report.
 *
 * @param sessionId - The session the reply was given in.
 * @param turnId - The reply the report is about.
 * @returns The report URL.
 */
export function getReportDefenseTurnUrl(sessionId: string, turnId: string): string {
  // The reply's own report endpoint
  return buildApiUrl(
    `${SESSIONS_PATH}/${encodeURIComponent(sessionId)}/turns/${encodeURIComponent(turnId)}/report`
  )
}

/**
 * Builds the URL for a defense conversation's feedback.
 *
 * @param sessionId - The session the feedback is about.
 * @returns The feedback URL.
 */
export function getDefenseFeedbackUrl(sessionId: string): string {
  // The session's own feedback endpoint
  return buildApiUrl(`${SESSIONS_PATH}/${encodeURIComponent(sessionId)}/feedback`)
}

/**
 * Builds the URL for reading a photo for a defense of a target.
 *
 * @param target - What is being defended, as the API names it.
 * @returns The read URL.
 */
export function getReadPhotoUrl(target: DefenseSessionTarget): string {
  // The read endpoint for the target
  return getTargetUrl(PHOTOS_PATH, target)
}

/**
 * Builds the URL for reading links to the caller's own photos that no message carries yet.
 *
 * @returns The links URL.
 */
export function getDefensePhotoLinksUrl(): string {
  // The links endpoint, under the photos one
  return buildApiUrl(`${PHOTOS_PATH}/links`)
}

/**
 * Builds the URL of a handoff code: pointing the student's code at what they are defending, or reading where a code
 * sends photos now.
 *
 * @returns The handoff URL.
 */
export function getPhotoHandoffUrl(): string {
  // The handoff endpoint
  return buildApiUrl(PHOTO_HANDOFF_PATH)
}

/**
 * Builds the URL for sending a photo through a handoff code.
 *
 * @param capturedAt - When the photo was taken.
 * @returns The send URL.
 */
export function getHandoffPhotosUrl(capturedAt: Date): string {
  // The photos endpoint, told when this photo was taken
  return buildApiUrl(`${PHOTO_HANDOFF_PATH}/photos`, { capturedAt: capturedAt.toISOString() })
}

/**
 * Builds the URL for taking the pages the student's phone sent to what they are defending.
 *
 * @returns The pages URL.
 */
export function getPhotoHandoffPagesUrl(): string {
  // The handoff's pages endpoint, told the target in the body
  return buildApiUrl(`${PHOTO_HANDOFF_PATH}/pages`)
}
