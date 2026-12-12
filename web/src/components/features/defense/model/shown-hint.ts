import type { OpenSession } from './defense-conversation-model'
import type { DefenseHint, DefenseSessionList, Turn } from './defense-types'

/**
 * What the chat holds about the conversation on screen.
 */
type ShownHintInput = {
  /** The saved session on screen as its latest read described it, or null while a fresh one is unsaved. */
  openSession: OpenSession | null
  /** The transcript on screen, oldest first. */
  turns: readonly Turn[]
  /** This problem's defense history, or undefined until it has been read. */
  history: DefenseSessionList | undefined
}

/**
 * Picks which of the API's answers about a hint stands for the conversation on screen. A fresh conversation goes by
 * what the history says a first hint costs. An open one goes by its copy in the history once that copy ends on the
 * same turn as the screen, since a later read also knows of a clock that ran out or a rewind. Until then it goes by
 * the open session's own latest read.
 *
 * @param input - What the chat holds about the conversation on screen.
 *
 * @returns Whether a hint can be asked now and what it costs, or null for a fresh conversation until the history is
 *   read.
 */
export function shownHint(input: ShownHintInput): DefenseHint | null {
  // A fresh conversation, which only the history speaks for
  if (input.openSession === null) {
    // Nothing said until the history is read
    if (input.history === undefined) {
      return null
    }

    // A first hint, costing points when a conversation started now would be graded
    return input.history.newConversationHintCostsPoints ? 'costsPoints' : 'free'
  }

  // The open conversation's id
  const openSessionId = input.openSession.id

  // The open conversation as the history last read it
  const historyCopy = input.history?.sessions.find((session) => session.id === openSessionId)

  // The turn the screen ends on, which a draft the backend hasn't taken yet has no id for
  const lastTurnId = input.turns.at(-1)?.id ?? null

  // The history's copy, once it has caught up with the screen
  if (historyCopy !== undefined && historyCopy.turns.at(-1)?.id === lastTurnId) {
    return historyCopy.hint
  }

  // Otherwise what the open session's own latest read said
  return input.openSession.hint
}
