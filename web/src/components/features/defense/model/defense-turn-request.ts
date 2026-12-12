import type { DefenseTarget } from './defense-target'

/**
 * A message the student typed.
 */
type TypedMessage = {
  /** The discriminant. */
  kind: 'typed'
  /** The message as markdown/math source. */
  content: string
  /** The photos whose text the message carries, in page order. */
  photoIds: readonly string[]
}

/**
 * A message the student sent by pressing the hint button. It carries no text: the API writes it.
 */
type HintClickMessage = {
  /** The discriminant. */
  kind: 'hintClick'
}

/**
 * What the student said in a turn: words they wrote, or a press of the hint button.
 */
export type SubmittedMessage = TypedMessage | HintClickMessage

/**
 * The student's turn as every turn request carries it, and the way to stop it.
 */
type SubmittedTurn = {
  /** What the student said. */
  message: SubmittedMessage
  /** Aborts the in-flight round-trip when the student stops the turn, or the conversation moves on without it. */
  signal: AbortSignal
}

/**
 * A request to open a brand-new defense session with the student's first turn: the backend mints the
 * session (its id comes back on the response), seeds it with the examiner's greeting, saves the turn,
 * and answers it in one round-trip. Only the target rides along: the backend looks the problem itself
 * up from it.
 */
type StartDefenseTurnRequest = SubmittedTurn & {
  /** Marks the request that opens a new session. */
  kind: 'start'
  /** What the new session is about. */
  target: DefenseTarget
}

/**
 * A request to advance an open defense session by one turn: the backend saves the student's turn,
 * answers it, and returns the grown session in one round-trip.
 */
type ContinueDefenseTurnRequest = SubmittedTurn & {
  /** Marks a request against an existing session. */
  kind: 'continue'
  /** The open session's id. */
  sessionId: string
}

/**
 * A request to advance a defense conversation by one turn: a start request to open a new session, or a continue
 * request to grow an open one.
 */
export type DefenseTurnRequest = StartDefenseTurnRequest | ContinueDefenseTurnRequest
