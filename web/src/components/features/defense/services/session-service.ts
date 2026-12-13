import { assertNever } from '@/components/shared/utils/assert-never'
import type { ApiCaller } from '@/hooks/use-api'
import type { ApiResult } from '@/types/api'

import type { DefenseTarget } from '../model/defense-target'
import { toWireTarget } from '../model/defense-target'
import type { DefenseTurnRequest, SubmittedMessage } from '../model/defense-turn-request'
import type {
  DefenseCopy,
  DefenseOutcome,
  DefenseSession,
  DefenseSessionList,
  DefenseSessionListItem,
  TurnReportCategories,
} from '../model/defense-types'
import {
  getContinueDefenseUrl,
  getDefenseCopyUrl,
  getDefenseFeedbackUrl,
  getDefenseSessionsUrl,
  getDeleteDefenseSessionUrl,
  getMyDefenseSessionsUrl,
  getReportDefenseTurnUrl,
  getRewindDefenseUrl,
  getStartDefenseUrl,
} from './defense-api-urls'

/**
 * The backend behind the defense surface: calls to the .NET API. Every call but the copy read speaks for a
 * signed-in student about their own conversations.
 */

/**
 * Reads the examiner's canned lines in the caller's language.
 *
 * @param apiCall - The API caller.
 * @returns The lines the chat shows before the backend has saved anything.
 */
export function fetchDefenseCopy(apiCall: ApiCaller): Promise<ApiResult<DefenseCopy>> {
  return apiCall<DefenseCopy>(() => getDefenseCopyUrl())
}

/**
 * Lists a target's defense sessions, most recently active first, with the caps a defense against it is
 * held to.
 *
 * @param apiCall - The authenticated API caller.
 * @param target - What the sessions are held against.
 * @returns The sessions held against the given target, the caps they are held to, and what a first hint in a new
 *   one costs.
 */
export function listSessions(
  apiCall: ApiCaller,
  target: DefenseTarget
): Promise<ApiResult<DefenseSessionList>> {
  // The target's sessions, read from its own route
  return apiCall<DefenseSessionList>(() => getDefenseSessionsUrl(toWireTarget(target)))
}

/**
 * Lists all of the user's defense sessions across every problem, most recently active first.
 *
 * @param apiCall - The authenticated API caller.
 * @returns The user's sessions across every problem.
 */
export function listMyDefenses(apiCall: ApiCaller): Promise<ApiResult<DefenseSessionListItem[]>> {
  return apiCall<DefenseSessionListItem[]>(() => getMyDefenseSessionsUrl())
}

/**
 * The request-body fields of a message the student typed.
 */
type TypedWireMessage = {
  /** The message as markdown/math source. */
  content: string
  /** The photos whose text the message carries, in page order. */
  photoIds: readonly string[]
  /** The discriminant: the message is not a press of the hint button. */
  isHintClick: false
}

/**
 * The request-body fields of a press of the hint button, which carries nothing else.
 */
type HintClickWireMessage = {
  /** The discriminant: the message is a press of the hint button. */
  isHintClick: true
}

/**
 * The request-body fields a student's message carries.
 */
type WireMessage = TypedWireMessage | HintClickWireMessage

/**
 * Builds the request-body fields for a student's message: their words and photos, or the bare mark of a hint click.
 *
 * @param message - What the student said.
 * @returns The fields the request body carries for it.
 */
function wireMessageOf(message: SubmittedMessage): WireMessage {
  // The kind of message, which decides the fields the body carries
  switch (message.kind) {
    // Words the student wrote, with the photos whose text they carry
    case 'typed':
      return { content: message.content, photoIds: message.photoIds, isHintClick: false }
    // A press of the hint button, which has nothing of its own to say
    case 'hintClick':
      return { isHintClick: true }
    // Every kind of message is handled above
    default:
      return assertNever(message)
  }
}

/**
 * Advances a defense conversation by one turn: sends the student's turn and returns the session grown
 * with it and the examiner's reply. A `start` request opens a new session; a `continue` request appends
 * to an open one.
 *
 * @param apiCall - The authenticated API caller.
 * @param request - The turn to submit and the context to answer it over.
 * @returns The updated session.
 */
export function submitTurn(
  apiCall: ApiCaller,
  request: DefenseTurnRequest
): Promise<ApiResult<DefenseSession>> {
  switch (request.kind) {
    // Open a new session against a problem
    case 'start':
      return apiCall<DefenseSession>(() => getStartDefenseUrl(), {
        method: 'POST',
        signal: request.signal,
        body: JSON.stringify({
          target: toWireTarget(request.target),
          ...wireMessageOf(request.message),
        }),
      })
    // Append the student's message to the open session
    case 'continue':
      return apiCall<DefenseSession>(() => getContinueDefenseUrl(request.sessionId), {
        method: 'POST',
        signal: request.signal,
        body: JSON.stringify(wireMessageOf(request.message)),
      })
    // Every request kind is handled above
    default:
      return assertNever(request)
  }
}

/**
 * Deletes a session.
 *
 * @param apiCall - The authenticated API caller.
 * @param sessionId - The id of the session to delete.
 * @returns The outcome of the delete.
 */
export function deleteSession(apiCall: ApiCaller, sessionId: string): Promise<ApiResult<void>> {
  return apiCall<void>(() => getDeleteDefenseSessionUrl(sessionId), { method: 'DELETE' })
}

/**
 * Rewinds a session to a chosen point, dropping every turn after it.
 *
 * @param apiCall - The authenticated API caller.
 * @param sessionId - The id of the session to rewind.
 * @param keepThroughSequence - The sequence of the last turn to keep; every later turn is deleted.
 * @returns The outcome of the rewind.
 */
export function rewindTurns(
  apiCall: ApiCaller,
  sessionId: string,
  keepThroughSequence: number
): Promise<ApiResult<void>> {
  return apiCall<void>(() => getRewindDefenseUrl(sessionId), {
    method: 'POST',
    body: JSON.stringify({ keepThroughSequence }),
  })
}

/**
 * Records what the student says about one examiner reply, replacing anything they said before.
 *
 * @param apiCall - The authenticated API caller.
 * @param sessionId - The id of the session the reported reply was given in.
 * @param turnId - The id of the reported reply.
 * @param categories - Praise alone, or every way the reply went wrong.
 * @param comment - The student's own account; empty when they gave none.
 * @returns The outcome of the report.
 */
export function reportTurn(
  apiCall: ApiCaller,
  sessionId: string,
  turnId: string,
  categories: TurnReportCategories,
  comment: string
): Promise<ApiResult<void>> {
  return apiCall<void>(() => getReportDefenseTurnUrl(sessionId, turnId), {
    method: 'PUT',
    body: JSON.stringify({ categories, comment }),
  })
}

/**
 * Records what a student says about a whole defense conversation, replacing anything they said
 * before.
 *
 * @param apiCall - The authenticated API caller.
 * @param sessionId - The id of the session being answered for.
 * @param outcome - What the examiner did for them.
 * @param comment - What they say in their own words; empty when they let the outcome stand alone.
 * @returns The outcome of the submission.
 */
export function submitFeedback(
  apiCall: ApiCaller,
  sessionId: string,
  outcome: DefenseOutcome,
  comment: string
): Promise<ApiResult<void>> {
  return apiCall<void>(() => getDefenseFeedbackUrl(sessionId), {
    method: 'PUT',
    body: JSON.stringify({ outcome, comment }),
  })
}

/**
 * Takes back what a student holds against one examiner reply, leaving it carrying nothing.
 *
 * @param apiCall - The authenticated API caller.
 * @param sessionId - The id of the session the reply was given in.
 * @param turnId - The id of the reply to stop holding anything against.
 * @returns The outcome of the withdrawal.
 */
export function withdrawTurnReport(
  apiCall: ApiCaller,
  sessionId: string,
  turnId: string
): Promise<ApiResult<void>> {
  return apiCall<void>(() => getReportDefenseTurnUrl(sessionId, turnId), { method: 'DELETE' })
}

/**
 * Takes back what a student said a whole defense conversation came to, leaving it unanswered.
 *
 * @param apiCall - The authenticated API caller.
 * @param sessionId - The id of the session to leave unanswered.
 * @returns The outcome of the withdrawal.
 */
export function withdrawFeedback(apiCall: ApiCaller, sessionId: string): Promise<ApiResult<void>> {
  return apiCall<void>(() => getDefenseFeedbackUrl(sessionId), { method: 'DELETE' })
}
