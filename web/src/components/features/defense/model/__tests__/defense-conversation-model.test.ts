import { describe, expect, it } from 'vitest'

import { assertNever } from '@/components/shared/utils/assert-never'
import { delay } from '@/components/shared/utils/async-utils'
import { ApiRequestError } from '@/lib/api/api-error'

import {
  DefenseConversationModel,
  type DefenseConversationServices,
  findFirstTurnAfter,
  findReadPassBefore,
  turnNameOf,
} from '../defense-conversation-model'
import { toWireTarget } from '../defense-target'
import type { DefenseTurnRequest, SubmittedMessage } from '../defense-turn-request'
import type {
  CandidateTurn,
  DefenseHint,
  DefenseProblem,
  DefenseSession,
  StoredTurn,
  Turn,
} from '../defense-types'

/** The problem every test defends. */
const SAMPLE_PROBLEM: DefenseProblem = {
  target: { kind: 'handout', environment: { handoutContentId: 'handout-1', environmentId: 'p1' } },
  statement: 'Prove it.',
}

/** The examiner's opening line. */
const OPENER = 'Walk me through your argument.'

/** The line the backend writes for a student who pressed the hint button. */
const HINT_LINE = 'I would like a hint.'

/**
 * Drains every pending microtask so the model's async chains settle up to their next suspension point.
 *
 * @returns A promise that resolves after the microtask queue empties.
 */
function flush(): Promise<void> {
  // A macrotask runs only after all microtasks have drained
  return delay(0)
}

/**
 * A controllable fake of the backend: an in-memory session store, plus gates and a fail-flag that let a
 * test hold a round-trip open or fail it by hand.
 */
class FakeBackend implements DefenseConversationServices {
  /** The in-memory session store. */
  store: DefenseSession[] = []

  /** The round-trips in flight, each held open until the test releases its gate. */
  submitCalls: Array<{ request: DefenseTurnRequest; gate: PromiseWithResolvers<void> }> = []

  /** When set, the next submitTurn throws this instead of saving. */
  nextSubmitError: Error | null = null

  /** When set, deleteSession waits on this before resolving. */
  deleteGate: PromiseWithResolvers<void> | null = null

  /** When set, the next deleteSession throws this instead of dropping the session. */
  nextDeleteError: Error | null = null

  /** When true, the next rewindTurns throws instead of truncating. */
  failNextRewind = false

  /** When set, rewindTurns waits on this before answering. */
  rewindGate: PromiseWithResolvers<void> | null = null

  /** Whether an abort rejects a held round-trip, as a real fetch does. */
  autoRejectOnAbort = true

  /** Whether the student is graded on every session this backend mints. */
  gradesNewSessions = false

  /** Whether a hint can be asked for, and what one costs, in the session each reply carries. */
  hintInReplies: DefenseHint = 'free'

  /** How many replies have been handed out, for distinct reply bodies. */
  private replyCount = 0

  /** How many sessions have been minted, for distinct server-side ids. */
  private sessionCount = 0

  /** How many turns have been stored, for distinct server-minted turn ids. */
  private turnCount = 0

  /** @inheritdoc */
  submitTurn = async (request: DefenseTurnRequest): Promise<DefenseSession> => {
    // Register the call, held open until the test releases it
    const gate = Promise.withResolvers<void>()
    this.submitCalls.push({ request, gate })

    // Reject the wait on abort, unless the test wants it to resolve after an abort
    request.signal.addEventListener('abort', () => {
      if (this.autoRejectOnAbort) {
        gate.reject(new DOMException('Aborted', 'AbortError'))
      }
    })

    // Hold the round-trip open until the test releases the gate
    await gate.promise

    // Throw the armed error once, carrying whatever code the test set
    if (this.nextSubmitError) {
      const error = this.nextSubmitError
      this.nextSubmitError = null
      throw error
    }

    // The student's turn
    const storedStudentTurn = studentTurnOf(request.message)

    // A distinct examiner reply
    const replyTurn: Turn = {
      id: null,
      createdAt: null,
      role: 'examiner',
      content: `probe ${(this.replyCount += 1)}`,
    }

    // Both new turns, stamped as the backend would
    const newTurns = this.stampTurns([storedStudentTurn, replyTurn])

    // A first turn creates the session, opening on the examiner's greeting — which the backend owns, so the
    // fake seeds its own rather than echoing anything the request carried
    if (request.kind === 'start') {
      // Assemble the new session under a server-minted id
      const session: DefenseSession = {
        id: `session-${(this.sessionCount += 1)}`,
        target: toWireTarget(request.target),
        // Argued against the problem's statement, which nothing here revises
        statement: SAMPLE_PROBLEM.statement,
        hasOlderStatement: false,
        turns: [
          ...this.stampTurns([
            {
              id: null,
              createdAt: null,
              role: 'examiner',
              content: OPENER,
            },
          ]),
          ...newTurns,
        ],
        feedback: null,
        reports: [],
        isGraded: this.gradesNewSessions,
        hint: this.hintInReplies,
      }

      // Store it
      this.store.push(session)

      // Hand the saved session back
      return session
    }

    // Locate the open session
    const target = this.store.find((session) => session.id === request.sessionId)

    // No session carries that id
    if (!target) {
      throw new Error(`session ${request.sessionId} not found`)
    }

    // Fold the new turns into it, with what the reply says of a hint now
    const updated: DefenseSession = {
      ...target,
      turns: [...target.turns, ...newTurns],
      hint: this.hintInReplies,
    }

    // Write the session back
    this.store = this.store.map((session) => (session.id === request.sessionId ? updated : session))

    // Hand the saved session back
    return updated
  }

  /** @inheritdoc */
  deleteSession = async (sessionId: string): Promise<void> => {
    // Hold the delete open while the gate is set
    if (this.deleteGate) {
      await this.deleteGate.promise
    }

    // Throw the armed error once, carrying whatever code the test set
    if (this.nextDeleteError) {
      const error = this.nextDeleteError
      this.nextDeleteError = null
      throw error
    }

    // Drop the session from the store
    this.store = this.store.filter((session) => session.id !== sessionId)
  }

  /** @inheritdoc */
  rewindTurns = async (sessionId: string, keepThroughSequence: number): Promise<void> => {
    // Hold the rewind open while the gate is set
    if (this.rewindGate) {
      await this.rewindGate.promise
    }

    // Fail once when armed
    if (this.failNextRewind) {
      this.failNextRewind = false
      throw new Error('rewind failed')
    }

    // Truncate the stored session to the kept prefix
    this.store = this.store.map((session) =>
      session.id === sessionId
        ? { ...session, turns: session.turns.slice(0, keepThroughSequence + 1) }
        : session
    )
  }

  /**
   * Stamps turns with an identity and a fixed timestamp, standing in for what the backend assigns
   * on save.
   *
   * @param turns - The turns to stamp.
   *
   * @returns The stored turns.
   */
  private stampTurns(turns: Turn[]): StoredTurn[] {
    // Every turn gets its own id and the same placeholder date
    return turns.map((turn) => ({ ...turn, id: `turn-${(this.turnCount += 1)}`, createdAt: 'ts' }))
  }
}

/**
 * Builds the student's turn as the backend stores it for a message: what they typed, with its photos, or the line the
 * backend writes for a press of the hint button.
 *
 * @param message - What the student said.
 *
 * @returns The turn, not yet stamped.
 */
function studentTurnOf(message: SubmittedMessage): Turn {
  // What the student did, which settles what the stored turn holds
  switch (message.kind) {
    // Words the student wrote, each photo kept under a link of its own
    case 'typed':
      return {
        id: null,
        createdAt: null,
        role: 'candidate',
        content: message.content,
        photos: message.photoIds.map((id) => ({ id, link: `stored/${id}`, crops: [] })),
        isHintClick: false,
      }
    // A press of the hint button, its line written by the backend
    case 'hintClick':
      return {
        id: null,
        createdAt: null,
        role: 'candidate',
        content: HINT_LINE,
        photos: [],
        isHintClick: true,
      }

    // Every kind of message is handled above
    default:
      return assertNever(message)
  }
}

/**
 * Reads a turn the test expects to be the student's.
 *
 * @param turn - The turn.
 *
 * @returns The turn, as the student's.
 */
function studentTurn(turn: Turn | undefined): CandidateTurn {
  // The student's, as the test reads it
  if (turn?.role === 'candidate') {
    return turn
  }

  // Anyone else's turn, or none, fails the test here
  throw new Error(`Expected the student's turn, got ${turn?.role ?? 'none'}`)
}

/**
 * Reads the photo ids a request names.
 *
 * @param request - The request the model sent.
 *
 * @returns The photo ids, in page order; none for a press of the hint button.
 */
function photoIdsOf(request: DefenseTurnRequest): readonly string[] {
  // What the student said, which settles what photos ride along
  switch (request.message.kind) {
    // Words the student wrote, with the photos they sent
    case 'typed':
      return request.message.photoIds
    // A press of the hint button, which carries none
    case 'hintClick':
      return []

    // Every kind of message is handled above
    default:
      return assertNever(request.message)
  }
}

/**
 * A model under test, its backing fake, and a read of how many history refreshes it has requested.
 */
type ModelHarness = {
  /** The model under test. */
  model: DefenseConversationModel
  /** The fake backend the model runs against. */
  backend: FakeBackend
  /** How many history refreshes the model has requested. */
  changes: () => number
}

/**
 * Builds a model over a fresh fake backend.
 *
 * @returns The model harness.
 */
function makeModel(): ModelHarness {
  // A fresh backend
  const backend = new FakeBackend()

  // How many history refreshes the model has requested
  let changes = 0

  // The model under test, wired to the fake
  const model = new DefenseConversationModel({
    problem: SAMPLE_PROBLEM,
    onSessionsChanged: () => {
      changes += 1
    },
  })

  // The model plus its controls
  return { model, backend, changes: () => changes }
}

/** The roles of a transcript, for terse assertions. */
function roles(turns: readonly Turn[]): string[] {
  // Just the author of each turn
  return turns.map((turn) => turn.role)
}

describe('DefenseConversationModel', () => {
  it('shows the student turn and the thinking indicator before the round-trip resolves', () => {
    // A fresh model
    const { model, backend } = makeModel()

    // Send a turn, leaving it unresolved
    void model.send('my answer', [], backend)

    // The student turn and the indicator are already on screen
    const state = model.getSnapshot()
    expect(roles(state.turns)).toEqual(['candidate'])
    expect(state.turns[0].content).toBe('my answer')
    expect(state.isThinking).toBe(true)
  })

  it('folds in the reply and opens the session when the round-trip resolves', async () => {
    // A model with a turn in flight
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()

    // Release the round-trip
    backend.submitCalls[0].gate.resolve()

    // The send reports the reply landed
    expect(await sent).toEqual({ kind: 'sent' })

    // The reply is shown, the indicator is gone, and the session is open and stored
    const state = model.getSnapshot()
    expect(roles(state.turns)).toEqual(['examiner', 'candidate', 'examiner'])
    expect(state.isThinking).toBe(false)
    expect(state.openSession).not.toBeNull()
    expect(backend.store).toHaveLength(1)
  })

  it('appends to the same open session on a later turn', async () => {
    // A model with one completed turn
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first

    // The open session's id, noted before the second turn
    const sessionId = model.getSnapshot().openSession?.id

    // Send a second turn and let it land
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second

    // The same session grew by the second exchange
    expect(model.getSnapshot().openSession?.id).toBe(sessionId)
    expect(backend.store).toHaveLength(1)
    expect(roles(model.getSnapshot().turns)).toEqual([
      'examiner',
      'candidate',
      'examiner',
      'candidate',
      'examiner',
    ])
  })

  it('sends each turn with its photos in page order, showing them until the stored ones come back', async () => {
    // A fresh model
    const { model, backend } = makeModel()

    // A first turn sent with one photo, previewing from the device
    const first = model.send('page one', [{ id: 'p1', link: 'blob:p1', crops: [] }], backend)
    await flush()

    // The opening request names the photo
    expect(photoIdsOf(backend.submitCalls[0].request)).toEqual(['p1'])

    // Let the first turn land
    backend.submitCalls[0].gate.resolve()
    await first

    // Two pages, in the order they were written
    const pages = [
      { id: 'p3', link: 'blob:p3', crops: [] },
      { id: 'p2', link: 'blob:p2', crops: [] },
    ]

    // A second turn sent with them
    const second = model.send('pages two and three', pages, backend)
    await flush()

    // The request growing the session names them in that order
    expect(photoIdsOf(backend.submitCalls[1].request)).toEqual(['p3', 'p2'])

    // While the second turn is out, it shows the pages as they preview
    const draftPages = studentTurn(model.getSnapshot().turns.at(-1)).photos
    expect(draftPages.map((photo) => photo.link)).toEqual(['blob:p3', 'blob:p2'])

    // Let the second turn land
    backend.submitCalls[1].gate.resolve()
    await second

    // The stored turn, just before the reply, shows the stored pages instead
    const storedPages = studentTurn(model.getSnapshot().turns.at(-2)).photos
    expect(storedPages.map((photo) => photo.link)).toEqual(['stored/p3', 'stored/p2'])
  })

  it('refuses a second send while a turn is in flight and mints a single session', async () => {
    // A model with a turn in flight
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)

    // A second send inside that window, as a double-tap would fire, is refused
    const second = await model.send('second', [], backend)
    expect(second).toEqual({ kind: 'busy' })

    // No second round-trip started
    expect(backend.submitCalls).toHaveLength(1)

    // Release the first and let it land
    backend.submitCalls[0].gate.resolve()
    await first

    // Exactly one session, holding only the first student turn
    expect(backend.store).toHaveLength(1)
    expect(roles(model.getSnapshot().turns).filter((role) => role === 'candidate')).toEqual([
      'candidate',
    ])
  })

  it('stops an in-flight turn, reclaiming it and saving nothing', async () => {
    // A model with a turn in flight
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    expect(backend.submitCalls).toHaveLength(1)

    // Stop hands the draft back at once
    const reclaimed = model.stop()
    expect(reclaimed).toBe('answer')

    // The send reports it was stopped
    expect(await sent).toEqual({ kind: 'stopped' })

    // The view is back to empty and nothing was saved
    const state = model.getSnapshot()
    expect(state.turns).toEqual([])
    expect(state.isThinking).toBe(false)
    expect(backend.store).toHaveLength(0)
  })

  it('sends a press of the hint button as a turn with no words of its own', async () => {
    // A fresh model
    const { model, backend } = makeModel()

    // Press the hint button, leaving the round-trip unresolved
    void model.sendHint(backend)

    // Let the request go out
    await flush()

    // The request names the press and nothing else
    expect(backend.submitCalls[0].request.message).toEqual({ kind: 'hintClick' })

    // Until the stored turn comes back, the transcript shows a marked turn with nothing in it
    const draft = studentTurn(model.getSnapshot().turns[0])
    expect(draft.isHintClick).toBe(true)
    expect(draft.content).toBe('')
  })

  it('has nothing to hand back when a press of the hint button is stopped', async () => {
    // A model with a hint request in flight
    const { model, backend } = makeModel()
    const sent = model.sendHint(backend)
    await flush()

    // Stopping the hint press reclaims no text, since the student wrote none
    expect(model.stop()).toBeNull()

    // The press is reported stopped
    expect(await sent).toEqual({ kind: 'stopped' })

    // And the transcript is as it was
    expect(model.getSnapshot().turns).toEqual([])
  })

  it('ignores a stop once the turn has settled', async () => {
    // A model whose turn has landed
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // A stop past the landing reclaims nothing
    expect(model.stop()).toBeNull()

    // The reply stands
    expect(roles(model.getSnapshot().turns)).toEqual(['examiner', 'candidate', 'examiner'])
  })

  it('discards a reply that resolves in the instant it is stopped', async () => {
    // A model whose round-trip resolves even after an abort
    const { model, backend } = makeModel()
    backend.autoRejectOnAbort = false
    const sent = model.send('answer', [], backend)
    await flush()

    // Release the round-trip and stop in the same tick, before its continuation runs
    backend.submitCalls[0].gate.resolve()
    const reclaimed = model.stop()

    // The stop wins: the turn is reclaimed and the late reply never reaches the view
    expect(reclaimed).toBe('answer')
    expect(await sent).toEqual({ kind: 'stopped' })
    const state = model.getSnapshot()
    expect(state.turns).toEqual([])
    expect(state.openSession).toBeNull()
  })

  it('treats a stopped turn as stopped even when the abandoned round-trip then fails outright', async () => {
    // A model whose backend ignores the abort rather than rejecting on it
    const { model, backend } = makeModel()
    backend.autoRejectOnAbort = false
    const sent = model.send('answer', [], backend)
    await flush()

    // Arm a non-abort failure
    backend.nextSubmitError = new Error('submit failed')

    // Stop the turn before it resolves
    const reclaimed = model.stop()

    // Let the abandoned round-trip run on and throw
    backend.submitCalls[0].gate.resolve()

    // The stop still wins: the draft is reclaimed and the failure never surfaces as an error
    expect(reclaimed).toBe('answer')
    expect(await sent).toEqual({ kind: 'stopped' })
    expect(model.getSnapshot().turns).toEqual([])
  })

  it('does not clobber a fresh conversation when a session switch abandons an in-flight turn', async () => {
    // A model with a turn in flight
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()

    // Switch to a fresh conversation mid-flight
    model.startNew()

    // The fresh view is empty and unsaved
    expect(model.getSnapshot().turns).toEqual([])
    expect(model.getSnapshot().openSession).toBeNull()

    // The abandoned round-trip resolves to superseded and never repaints the fresh view
    expect(await sent).toEqual({ kind: 'superseded' })
    expect(model.getSnapshot().turns).toEqual([])
  })

  it('reports failed and rolls back when the round-trip errors', async () => {
    // A model whose next round-trip fails
    const { model, backend } = makeModel()
    backend.nextSubmitError = new Error('submit failed')

    // Send into the failing round-trip
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()

    // The send reports the failure, with no code since the fake threw a bare error
    expect(await sent).toEqual({ kind: 'failed', errorCode: undefined })

    // The optimistic turn is rolled back and nothing was saved
    const state = model.getSnapshot()
    expect(state.turns).toEqual([])
    expect(state.isThinking).toBe(false)
    expect(backend.store).toHaveLength(0)
  })

  it('carries the backend failure code out of a failed send', async () => {
    // A model whose next round-trip throws a coded backend error
    const { model, backend } = makeModel()
    backend.nextSubmitError = new ApiRequestError({
      message: 'too many turns',
      statusCode: 422,
      errorCode: 'DefenseMessageLimit',
    })

    // Send into the coded failure
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()

    // The send reports the failure carrying the backend's code
    expect(await sent).toEqual({ kind: 'failed', errorCode: 'DefenseMessageLimit' })
  })

  it('opens a stored session on resume', async () => {
    // A model with one completed session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // The stored session to come back to
    const stored = backend.store[0]

    // Step away to a fresh conversation
    model.startNew()

    // Resume the stored session
    model.resume(stored)

    // Its transcript and id are shown
    const state = model.getSnapshot()
    expect(state.openSession?.id).toBe(stored.id)
    expect(state.turns).toEqual(stored.turns)
  })

  it("carries the open session's grading and hint, which a fresh conversation has none of", async () => {
    // A model over a backend grading every conversation it mints, where a hint costs points
    const { model, backend } = makeModel()
    backend.gradesNewSessions = true
    backend.hintInReplies = 'costsPoints'

    // A first turn, which mints one
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // The session the first turn minted
    const minted = backend.store[0]

    // Graded, with a hint costing points, from the moment the reply opens it
    expect(model.getSnapshot().openSession).toEqual({
      id: minted.id,
      isGraded: true,
      hint: 'costsPoints',
    })

    // Step away to a fresh conversation
    model.startNew()

    // A fresh conversation has no session yet
    expect(model.getSnapshot().openSession).toBeNull()

    // Back to the graded one
    model.resume(minted)

    // It reopens graded, with a hint costing points
    expect(model.getSnapshot().openSession).toEqual({
      id: minted.id,
      isGraded: true,
      hint: 'costsPoints',
    })
  })

  it("goes by each reply's word on a hint, which a later reply in the same conversation can change", async () => {
    // A model over a backend where a hint costs points
    const { model, backend } = makeModel()
    backend.hintInReplies = 'costsPoints'

    // A first turn, which opens the conversation
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first

    // The next reply ends the conversation, so a hint can no longer be asked for
    backend.hintInReplies = 'unavailable'

    // A second turn, which the ending reply answers
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second

    // The open session says what the latest reply did
    expect(model.getSnapshot().openSession?.hint).toBe('unavailable')
  })

  it('abandons an in-flight turn when another session is resumed', async () => {
    // A model with one completed, stored session
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const firstSession = backend.store[0]

    // A second conversation with its turn in flight
    model.startNew()
    const second = model.send('second', [], backend)
    await flush()

    // Resume the first session mid-flight
    model.resume(firstSession)

    // The resumed session is on screen
    expect(model.getSnapshot().openSession?.id).toBe(firstSession.id)

    // The abandoned turn resolves to superseded and never repaints the resumed session
    expect(await second).toEqual({ kind: 'superseded' })
    expect(model.getSnapshot().turns).toEqual(firstSession.turns)
  })

  it('ignores a re-resume of the open session from a stale snapshot', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // The live transcript and epoch, before the stale re-resume
    const live = model.getSnapshot()

    // A lagging history snapshot of the same session, missing its latest turns
    const stale: DefenseSession = {
      ...backend.store[0],
      turns: backend.store[0].turns.slice(0, 1),
    }

    // Re-resume the already-open session from that stale copy
    model.resume(stale)

    // The open view is untouched: the stale copy never truncates the live transcript or remounts it
    expect(model.getSnapshot().turns).toEqual(live.turns)
    expect(model.getSnapshot().conversationEpoch).toBe(live.conversationEpoch)
  })

  it('starts fresh when the open session is deleted', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const sessionId = backend.store[0].id

    // Delete the open session
    await model.deleteSession(sessionId, backend)

    // The conversation resets and the session is gone
    const state = model.getSnapshot()
    expect(state.openSession).toBeNull()
    expect(state.turns).toEqual([])
    expect(backend.store).toHaveLength(0)
  })

  it('leaves the open conversation untouched when a different session is deleted', async () => {
    // A model with one completed session
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const firstId = backend.store[0].id

    // A second completed session after a fresh start
    model.startNew()
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second
    const secondId = backend.store[1].id

    // Delete the older, non-open session
    await model.deleteSession(firstId, backend)

    // The open conversation stays, only the deleted session leaves the store
    expect(model.getSnapshot().openSession?.id).toBe(secondId)
    expect(backend.store.map((session) => session.id)).toEqual([secondId])
  })

  it('keeps the open conversation on screen when deleting it fails', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const sessionId = backend.store[0].id

    // Arm a delete failure
    backend.nextDeleteError = new Error('delete failed')

    // Delete the open session into the failure
    const outcome = await model.deleteSession(sessionId, backend)

    // The delete reports failure and the open transcript is left exactly as it was
    expect(outcome).toEqual({ kind: 'failed', errorCode: undefined })
    expect(model.getSnapshot().openSession?.id).toBe(sessionId)
    expect(roles(model.getSnapshot().turns)).toEqual(['examiner', 'candidate', 'examiner'])
  })

  it('treats deleting an already-gone session as a successful delete', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const sessionId = backend.store[0].id

    // Arm a not-found failure, as the backend raises for a session deleted elsewhere
    backend.nextDeleteError = new ApiRequestError({
      message: 'gone',
      statusCode: 404,
      errorCode: 'DefenseSessionNotFound',
    })

    // Delete the open session
    const outcome = await model.deleteSession(sessionId, backend)

    // The end state matches intent, so it resolves as done and drops back to a fresh conversation
    expect(outcome).toEqual({ kind: 'done' })
    expect(model.getSnapshot().openSession).toBeNull()
    expect(model.getSnapshot().turns).toEqual([])
  })

  it('rewinds the open conversation to the kept prefix', async () => {
    // A model grown to two exchanges: examiner, candidate, examiner, candidate, examiner
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second

    // Rewind to the first examiner reply, dropping the second exchange
    const outcome = await model.rewind(2, backend)

    // The rewind reports it landed and the view keeps only the 0..2 prefix
    expect(outcome).toEqual({ kind: 'done' })
    expect(roles(model.getSnapshot().turns)).toEqual(['examiner', 'candidate', 'examiner'])

    // The stored session was truncated to match
    expect(roles(backend.store[0].turns)).toEqual(['examiner', 'candidate', 'examiner'])
  })

  it('leaves a conversation opened while a rewind was out as it is', async () => {
    // A fresh model
    const { model, backend, changes } = makeModel()

    // Two sessions, each grown to two exchanges
    for (const [index, content] of ['a1', 'a2', 'b1', 'b2'].entries()) {
      // The second session starts fresh
      if (index === 2) model.startNew()

      // Each exchange lands
      const sent = model.send(content, [], backend)
      await flush()
      backend.submitCalls[index].gate.resolve()
      await sent
    }

    // The two stored sessions, oldest first
    const [firstSession, secondSession] = backend.store

    // Back on the first session
    model.resume(firstSession)

    // The next rewind held on its way
    backend.rewindGate = Promise.withResolvers<void>()

    // A rewind of the first session to its first reply
    const rewound = model.rewind(2, backend)

    // The second session opened meanwhile
    model.resume(secondSession)

    // How many history refreshes were asked for before the rewind landed
    const changesBefore = changes()

    // Let the rewind land
    backend.rewindGate.resolve()

    // The rewind reports the view moved on, and the second session keeps its whole transcript
    expect(await rewound).toEqual({ kind: 'superseded' })
    expect(model.getSnapshot().turns).toHaveLength(5)

    // The first session was truncated all the same, and the history asked to show it so
    expect(roles(backend.store[0].turns)).toEqual(['examiner', 'candidate', 'examiner'])
    expect(changes()).toBe(changesBefore + 1)
  })

  it('keeps a turn going that was sent in a conversation opened while a rewind was out', async () => {
    // A fresh model
    const { model, backend } = makeModel()

    // Two sessions, each grown to two exchanges
    for (const [index, content] of ['a1', 'a2', 'b1', 'b2'].entries()) {
      // The second session starts fresh
      if (index === 2) model.startNew()

      // Each exchange lands
      const sent = model.send(content, [], backend)
      await flush()
      backend.submitCalls[index].gate.resolve()
      await sent
    }

    // The two stored sessions, oldest first
    const [firstSession, secondSession] = backend.store

    // Back on the first session
    model.resume(firstSession)

    // The next rewind held on its way
    backend.rewindGate = Promise.withResolvers<void>()

    // A rewind of the first session to its first reply
    const rewound = model.rewind(2, backend)

    // The second session opened meanwhile
    model.resume(secondSession)

    // A turn sent in the second session, its reply still out
    const sentMeanwhile = model.send('b3', [], backend)
    await flush()

    // Let the rewind land
    backend.rewindGate.resolve()
    await rewound

    // Let the reply land
    backend.submitCalls[4].gate.resolve()

    // The turn went through, its reply landing in the second session
    expect(await sentMeanwhile).toEqual({ kind: 'sent' })
    expect(model.getSnapshot().turns).toHaveLength(7)
  })

  it('reports failed and leaves the transcript untouched when the rewind errors', async () => {
    // A completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // Arm a rewind failure
    backend.failNextRewind = true

    // Attempt the rewind
    const outcome = await model.rewind(0, backend)

    // The failure is reported and the full transcript stands
    expect(outcome).toEqual({ kind: 'failed', errorCode: undefined })
    expect(roles(model.getSnapshot().turns)).toEqual(['examiner', 'candidate', 'examiner'])
  })

  it('abandons an in-flight turn when the conversation is rewound', async () => {
    // A model with one completed exchange and a second turn left in flight
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const second = model.send('second', [], backend)
    await flush()
    expect(model.getSnapshot().isThinking).toBe(true)

    // Rewind mid-flight to the first examiner reply
    const outcome = await model.rewind(2, backend)

    // The rewind lands, the abandoned turn resolves to superseded, and the idle view is the kept prefix
    expect(outcome).toEqual({ kind: 'done' })
    expect(await second).toEqual({ kind: 'superseded' })
    const state = model.getSnapshot()
    expect(roles(state.turns)).toEqual(['examiner', 'candidate', 'examiner'])
    expect(state.isThinking).toBe(false)
  })

  it('reports failed without a round-trip on an unsaved conversation', async () => {
    // A fresh, unsaved model
    const { model, backend } = makeModel()

    // A rewind has no saved conversation to truncate
    const outcome = await model.rewind(0, backend)

    // It fails up front, leaving the empty view in place
    expect(outcome).toEqual({ kind: 'failed', errorCode: undefined })
    expect(model.getSnapshot().turns).toEqual([])
  })

  it('shows a resumed conversation answer and asks again on a fresh one', async () => {
    // A model with one completed, stored session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // That session as the history hands it back once the student has summed it up
    const answered: DefenseSession = {
      ...backend.store[0],
      feedback: { outcome: 'foundTheMistake', comment: null },
    }

    // Step away, so reopening it is a real switch rather than a no-op re-resume
    model.startNew()

    // Reopen it
    model.resume(answered)

    // Its answer comes with it, so the conversation stops asking
    expect(model.getSnapshot().currentFeedback).toEqual({
      outcome: 'foundTheMistake',
      comment: null,
    })

    // Step away to a fresh conversation
    model.startNew()

    // Which carries no answer of its own, so it asks
    expect(model.getSnapshot().currentFeedback).toBeNull()
  })

  it('ignores an answer that lands after the conversation has moved on', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const answeredSessionId = backend.store[0].id

    // Step away before the answer's round-trip lands
    model.startNew()

    // The answer lands, naming the session it was given for
    model.setFeedback(answeredSessionId, { outcome: 'confirmedTheSolution', comment: null })

    // The conversation on screen is a different one, so it is left asking
    expect(model.getSnapshot().currentFeedback).toBeNull()
  })

  it('ignores a report that lands after the conversation has moved on', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const reportedSessionId = backend.store[0].id
    const reportedTurnId = backend.store[0].turns[2].id

    // Step away before the report's round-trip lands
    model.startNew()

    // The report lands, naming the session its reply was given in
    model.setReport(reportedSessionId, {
      turnId: reportedTurnId,
      categories: ['saidSomethingWrong'],
      comment: null,
    })

    // The conversation on screen holds none of that conversation's replies, so nothing is marked
    expect(model.getSnapshot().reports.size).toBe(0)
  })

  it('keeps a conversation answered through the turns that follow it', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const sessionId = backend.store[0].id

    // Answer for the conversation
    model.setFeedback(sessionId, { outcome: 'notEnoughHelp', comment: null })

    // Carry on with it: the reply this turn brings back was composed before the answer landed, so
    // folding its view of the conversation in would undo it
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second

    // The conversation still says what the student said it came to
    expect(model.getSnapshot().currentFeedback?.outcome).toBe('notEnoughHelp')
  })

  it('keeps a reply reported through the turns that follow it', async () => {
    // A model with one completed, open session
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const sessionId = backend.store[0].id
    const replyId = backend.store[0].turns[2].id

    // Report the reply
    model.setReport(sessionId, {
      turnId: replyId,
      categories: ['saidSomethingWrong'],
      comment: 'which case?',
    })

    // Carry on with the conversation: the reply this turn brings back was composed before the report
    // landed, so folding its view of the conversation in would undo it
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second

    // The reply is still reported
    expect(model.getSnapshot().reports.get(replyId)?.categories).toEqual(['saidSomethingWrong'])
  })

  it('keeps a surviving reply reported through a rewind', async () => {
    // A model grown to two exchanges: examiner, candidate, examiner, candidate, examiner
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second
    const sessionId = backend.store[0].id
    const keptReplyId = backend.store[0].turns[2].id

    // Report the first of the examiner's replies
    model.setReport(sessionId, { turnId: keptReplyId, categories: ['gaveAway'], comment: null })

    // Rewind to it, dropping the second exchange
    await model.rewind(2, backend)

    // The reply survived the cut, so what the student holds against it survives with it
    expect(model.getSnapshot().reports.get(keptReplyId)?.categories).toEqual(['gaveAway'])
  })

  it('reopens a conversation already showing what was reported in it', async () => {
    // A model with one completed session, whose reply the student reported in an earlier sitting
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const stored = backend.store[0]
    const replyId = stored.turns[2].id
    stored.reports = [
      { turnId: replyId, categories: ['misunderstood'], comment: 'the bound is wrong' },
    ]

    // Step away
    model.startNew()

    // Come back to it
    model.resume(stored)

    // The reply is marked again, carrying what was said about it
    expect(model.getSnapshot().reports.get(replyId)?.categories).toEqual(['misunderstood'])
  })

  it('keeps every reported reply marked as another one is reported', async () => {
    // A model grown to two exchanges, so it holds two of the examiner's replies
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second
    const sessionId = backend.store[0].id
    const firstReplyId = backend.store[0].turns[2].id
    const secondReplyId = backend.store[0].turns[4].id

    // Report the first of the replies
    model.setReport(sessionId, { turnId: firstReplyId, categories: ['gaveAway'], comment: null })

    // Then the second
    model.setReport(sessionId, { turnId: secondReplyId, categories: ['tone'], comment: null })

    // Each reply carries its own, so reporting one didn't take the other with it
    const { reports } = model.getSnapshot()
    expect(reports.get(firstReplyId)?.categories).toEqual(['gaveAway'])
    expect(reports.get(secondReplyId)?.categories).toEqual(['tone'])
  })

  it('replaces what is held against a reply when the student revises it', async () => {
    // A model with one completed, open session whose reply is already reported
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const sessionId = backend.store[0].id
    const replyId = backend.store[0].turns[2].id
    model.setReport(sessionId, { turnId: replyId, categories: ['gaveAway'], comment: null })

    // Revise what is held against it
    model.setReport(sessionId, { turnId: replyId, categories: ['tone'], comment: 'she was rude' })

    // The reply carries the revision, and carries it in place of the first complaint rather than
    // beside it
    const { reports } = model.getSnapshot()
    expect(reports.size).toBe(1)
    expect(reports.get(replyId)).toEqual({
      turnId: replyId,
      categories: ['tone'],
      comment: 'she was rude',
    })
  })

  it('stops holding anything against a reply once it is taken back', async () => {
    // A model with one completed, open session whose reply is reported
    const { model, backend } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    const sessionId = backend.store[0].id
    const replyId = backend.store[0].turns[2].id
    model.setReport(sessionId, { turnId: replyId, categories: ['tone'], comment: null })
    const before = model.getSnapshot().reports

    // Take it back
    model.clearReport(sessionId, replyId)

    // The reply carries nothing again
    expect(model.getSnapshot().reports.has(replyId)).toBe(false)

    // Under a map of its own, since subscribers are handed the state itself and compare it by
    // identity
    expect(model.getSnapshot().reports).not.toBe(before)
  })

  it('leaves what was said about one conversation behind when another is resumed', async () => {
    // A model with two completed, stored conversations
    const { model, backend } = makeModel()
    const first = model.send('first', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await first
    model.startNew()
    const second = model.send('second', [], backend)
    await flush()
    backend.submitCalls[1].gate.resolve()
    await second

    // The first one as the history hands it back, summed up and with a reported reply
    const answered: DefenseSession = {
      ...backend.store[0],
      feedback: { outcome: 'wasOff', comment: null },
      reports: [{ turnId: backend.store[0].turns[2].id, categories: ['tone'], comment: null }],
    }

    // Reopen it
    model.resume(answered)

    // Then move on to the one the student never said anything about
    model.resume(backend.store[1])

    // Which is left asking, with none of the first conversation's replies marked
    const state = model.getSnapshot()
    expect(state.currentFeedback).toBeNull()
    expect(state.reports.size).toBe(0)
  })

  it('requests a history refresh after a turn lands, a rewind, and a delete', async () => {
    // A model with a completed, open session
    const { model, backend, changes } = makeModel()
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent

    // The landed turn asked the history to refresh once
    expect(changes()).toBe(1)

    // Rewind to the examiner opener, dropping the rest
    await model.rewind(0, backend)

    // The rewind asked the history to refresh again, so a resume can't restore the dropped turns
    expect(changes()).toBe(2)

    // Delete the open session
    await model.deleteSession(backend.store[0].id, backend)

    // The delete asked the history to refresh a third time
    expect(changes()).toBe(3)
  })

  it('bumps the conversation epoch on a switch but not within a conversation', async () => {
    // A model and its starting epoch
    const { model, backend } = makeModel()
    const start = model.getSnapshot().conversationEpoch

    // A send stays within the same conversation
    const sent = model.send('answer', [], backend)
    await flush()
    backend.submitCalls[0].gate.resolve()
    await sent
    expect(model.getSnapshot().conversationEpoch).toBe(start)

    // Starting fresh switches conversation
    model.startNew()
    expect(model.getSnapshot().conversationEpoch).toBe(start + 1)
  })

  it('notifies subscribers on change and stops after unsubscribe', () => {
    // A model with a change counter subscribed
    const { model } = makeModel()
    let notifications = 0
    const unsubscribe = model.subscribe(() => {
      notifications += 1
    })

    // Change state
    model.startNew()

    // The listener fired
    expect(notifications).toBeGreaterThan(0)

    // Note the count before detaching
    const seen = notifications

    // Detach the listener
    unsubscribe()

    // Another state change
    model.startNew()

    // The detached listener stayed silent
    expect(notifications).toBe(seen)
  })
})

describe('findFirstTurnAfter', () => {
  // A conversation whose three turns are a minute apart
  const TURNS: StoredTurn[] = [
    {
      id: 't1',
      role: 'examiner',
      content: 'Hello.',
      createdAt: '2026-08-01T10:00:00.000Z',
    },
    {
      id: 't2',
      role: 'candidate',
      content: 'My proof.',
      createdAt: '2026-08-01T10:01:00.000Z',
      photos: [],
      isHintClick: false,
    },
    {
      id: 't3',
      role: 'examiner',
      content: 'Go on.',
      createdAt: '2026-08-01T10:02:00.000Z',
    },
  ]

  it('finds where a reader coming back left off', () => {
    // Read as far as the first turn
    const first = findFirstTurnAfter(TURNS, '2026-08-01T10:00:30.000Z')

    // The turn right after that moment is where the reader picks up
    expect(first?.id).toBe('t2')
  })

  it('counts a turn authored on the boundary as already read', () => {
    // Read up to the very moment the second turn was authored
    const first = findFirstTurnAfter(TURNS, '2026-08-01T10:01:00.000Z')

    // That turn counts as already read, so the one after it is the first new one
    expect(first?.id).toBe('t3')
  })

  it('finds nothing once the whole conversation has been read', () => {
    // Read past the last turn, so nothing arrived since
    expect(findFirstTurnAfter(TURNS, '2026-08-01T11:00:00.000Z')).toBeNull()
  })

  it('marks nothing new when nobody has read it', () => {
    // No moment to measure against, so nothing counts as new
    expect(findFirstTurnAfter(TURNS, null)).toBeNull()
  })
})

describe('findReadPassBefore', () => {
  // A conversation opening on a pair saved together, carried on a minute later and again after that
  const TURNS: StoredTurn[] = [
    {
      id: 't1',
      role: 'examiner',
      content: 'Hello.',
      createdAt: '2026-08-01T10:00:00.000Z',
    },
    {
      id: 't2',
      role: 'candidate',
      content: 'My proof.',
      createdAt: '2026-08-01T10:00:00.000Z',
      photos: [],
      isHintClick: false,
    },
    {
      id: 't3',
      role: 'examiner',
      content: 'Go on.',
      createdAt: '2026-08-01T10:01:00.000Z',
    },
    {
      id: 't4',
      role: 'candidate',
      content: 'Then k is even.',
      createdAt: '2026-08-01T10:02:00.000Z',
      photos: [],
      isHintClick: false,
    },
  ]

  it('stops the pass on the turn before the one to pick up from', () => {
    // Pick the conversation up from the last turn
    const boundary = findReadPassBefore(TURNS, 't4')

    // The pass stops on the turn before it, leaving the one message after it to read
    expect(boundary).toEqual({
      readAt: '2026-08-01T10:01:00.000Z',
      firstNewTurnId: 't4',
      unreadStudentMessageCount: 1,
    })
  })

  it('takes a turn saved in the same moment along with it', () => {
    // Pick it up from the reply the opening message shares a moment with
    const boundary = findReadPassBefore(TURNS, 't2')

    // Which no moment can fall between, so the opener goes back to being unread too and names where to pick up
    expect(boundary).toEqual({ readAt: null, firstNewTurnId: 't1', unreadStudentMessageCount: 2 })
  })

  it('leaves nothing read when the conversation opens on the turn', () => {
    // Pick it up from the very first turn
    const boundary = findReadPassBefore(TURNS, 't1')

    // Nothing precedes it, so the pass reaches nothing and the whole conversation is left to read
    expect(boundary).toEqual({ readAt: null, firstNewTurnId: 't1', unreadStudentMessageCount: 2 })
  })

  it('counts no message when only the examiner spoke after the pass', () => {
    // Pick it up from a reply nothing of the student's follows
    const boundary = findReadPassBefore(
      [
        ...TURNS,
        {
          id: 't5',
          role: 'examiner',
          content: 'Go on.',
          createdAt: '2026-08-01T10:03:00.000Z',
        },
      ],
      't5'
    )

    // Something is left to read, but none of it is theirs, which is the case the queue's own unread flag carries
    expect(boundary).toEqual({
      readAt: '2026-08-01T10:02:00.000Z',
      firstNewTurnId: 't5',
      unreadStudentMessageCount: 0,
    })
  })

  it('leaves nothing read for a turn the conversation does not hold', () => {
    // Pick it up from a turn belonging to no conversation on screen
    const boundary = findReadPassBefore(TURNS, 'gone')

    // Which names no moment to stop on
    expect(boundary).toEqual({ readAt: null, firstNewTurnId: 't1', unreadStudentMessageCount: 2 })
  })
})

describe('turnNameOf', () => {
  it("gives a student's message and the reply to it one number", () => {
    // The opener, then two exchanges
    expect([0, 1, 2, 3, 4].map(turnNameOf)).toEqual([
      { role: 'examiner', number: 0 },
      { role: 'candidate', number: 1 },
      { role: 'examiner', number: 1 },
      { role: 'candidate', number: 2 },
      { role: 'examiner', number: 2 },
    ])
  })
})
