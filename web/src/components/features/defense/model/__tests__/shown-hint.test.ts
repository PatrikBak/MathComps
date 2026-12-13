import { describe, expect, it } from 'vitest'

import type { OpenSession } from '../defense-conversation-model'
import type { DefenseHint, DefenseSession, DefenseSessionList, StoredTurn } from '../defense-types'
import { shownHint } from '../shown-hint'

describe('shownHint', () => {
  /**
   * Builds one saved turn.
   *
   * @param id - What names it.
   *
   * @returns The turn.
   */
  function saved(id: string): StoredTurn {
    // A student turn saved at a fixed moment
    return {
      id,
      createdAt: '2026-12-13T10:00:00.000Z',
      role: 'candidate',
      content: 'x',
      photos: [],
      isHintClick: false,
    }
  }

  /**
   * Builds the history holding one conversation.
   *
   * @param turnIds - What names each of the conversation's turns, oldest first.
   * @param hint - What the history says of a hint in it.
   *
   * @returns The history.
   */
  function historyOf(turnIds: readonly string[], hint: DefenseHint): DefenseSessionList {
    // The one conversation, as the history read it
    const session: DefenseSession = {
      id: 'session-1',
      target: { kind: 'problem', problemId: 'p' },
      statement: 's',
      hasOlderStatement: false,
      turns: turnIds.map(saved),
      feedback: null,
      reports: [],
      isGraded: true,
      hint,
    }

    // The history around it
    return {
      sessions: [session],
      limits: {
        maxCandidateChars: 3000,
        maxFeedbackCommentChars: 500,
        maxMessagesPerDefense: 20,
        maxPhotosPerMessage: 3,
        photoLongEdge: 2000,
      },
      newConversationHintCostsPoints: false,
    }
  }

  /**
   * Builds the conversation on screen as its latest turn came back.
   *
   * @param hint - What that turn said of a hint.
   *
   * @returns The open session.
   */
  function opened(hint: DefenseHint): OpenSession {
    // The history's one conversation
    return { id: 'session-1', isGraded: true, hint }
  }

  it('says nothing about a fresh conversation until the history is read', () => {
    // Read before the history has come
    const hint = shownHint({ openSession: null, turns: [], history: undefined })

    // Nothing said yet
    expect(hint).toBeNull()
  })

  it('reads a fresh conversation off what the history says a first hint costs', () => {
    // The history saying a conversation started now would be graded
    const history = { ...historyOf([], 'free'), newConversationHintCostsPoints: true }

    // Read for a conversation not started yet
    const hint = shownHint({ openSession: null, turns: [], history })

    // A first hint costs points
    expect(hint).toBe('costsPoints')
  })

  it("goes by the history's copy once it ends on the turn the screen ends on", () => {
    // The history read again after the clock ran out, the conversation unchanged
    const history = historyOf(['t1', 't2'], 'free')

    // Read for the open conversation, whose own latest turn said a hint costs points
    const hint = shownHint({
      openSession: opened('costsPoints'),
      turns: [saved('t1'), saved('t2')],
      history,
    })

    // The later read stands
    expect(hint).toBe('free')
  })

  it('goes by the latest turn while the history still ends on an earlier one', () => {
    // The history read before the examiner's latest reply came back
    const history = historyOf(['t1', 't2'], 'free')

    // Read for the open conversation, its latest reply having ended it
    const hint = shownHint({
      openSession: opened('unavailable'),
      turns: [saved('t1'), saved('t2'), saved('t3'), saved('t4')],
      history,
    })

    // What the reply said stands
    expect(hint).toBe('unavailable')
  })

  it('goes by the latest turn of a conversation the history has not read yet', () => {
    // The history read before the conversation's first turn minted it
    const history = { ...historyOf([], 'free'), sessions: [] }

    // Read for the conversation its first turn opened
    const hint = shownHint({
      openSession: opened('costsPoints'),
      turns: [saved('t1'), saved('t2')],
      history,
    })

    // What the turn said stands
    expect(hint).toBe('costsPoints')
  })
})
