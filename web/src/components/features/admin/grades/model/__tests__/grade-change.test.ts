import { describe, expect, it } from 'vitest'

import { applyGradeChange, markClickChange } from '../grade-change'
import { type Grade, type GradeStanding, UNGRADED } from '../grade-types'

/** The grader every grade here was last changed by. */
const GRADER = { id: 'grader', username: 'Grader', email: null }

/**
 * Builds what the graders wrote for a grade, filling in whatever the test is not about.
 * @param fields - The fields the test is about.
 * @returns The grade.
 */
function gradeOf(fields: Partial<Grade>): Grade {
  // A 5 with no help and no comment, overridden where the test says
  return {
    mark: 5,
    help: 0,
    internalComment: '',
    updatedAt: '2026-09-27T10:00:00Z',
    updatedBy: GRADER,
    ...fields,
  }
}

describe('markClickChange', () => {
  it('sends only the mark for a first grade', () => {
    // Nothing given yet, so nothing else moves
    expect(markClickChange(UNGRADED, 4)).toEqual({ mark: { value: 4 } })
  })

  it('takes the mark back when the chosen one is clicked again, and the help resting on it', () => {
    // A 5 with 2 of it from Mathilda
    const standing: GradeStanding = { kind: 'open', grade: gradeOf({ mark: 5, help: 2 }) }

    // Clicking 5 again leaves no help, which needs a mark
    expect(markClickChange(standing, 5)).toEqual({ mark: { value: null }, help: 0 })
  })

  it('keeps a final mark when the chosen one is clicked again, and still corrects it', () => {
    // A final 5
    const standing: GradeStanding = { kind: 'final', grade: gradeOf({ mark: 5 }) }

    // Clicking 5 again moves nothing
    expect(markClickChange(standing, 5)).toBeNull()

    // Clicking 3 corrects it
    expect(markClickChange(standing, 3)).toEqual({ mark: { value: 3 } })
  })

  it('pulls the help down with a mark lowered beneath it, and only then', () => {
    // A 5 with 3 of it from Mathilda
    const standing: GradeStanding = { kind: 'open', grade: gradeOf({ mark: 5, help: 3 }) }

    // Lowered under the help, which pulls the help down to it
    expect(markClickChange(standing, 2)).toEqual({ mark: { value: 2 }, help: 2 })

    // Lowered to where the help still fits, which leaves the help be
    expect(markClickChange(standing, 4)).toEqual({ mark: { value: 4 } })
  })
})

describe('applyGradeChange', () => {
  it('tells a mark taken back apart from a mark left alone', () => {
    // A graded 5
    const grade = gradeOf({ mark: 5 })

    // Another grader
    const author = { id: 'other', username: 'Other', email: null }

    // A mark taken back
    expect(
      applyGradeChange({ kind: 'open', grade }, { mark: { value: null } }, author, 'now').grade
        ?.mark
    ).toBeNull()

    // A mark left alone by a change to the comment
    expect(
      applyGradeChange({ kind: 'open', grade }, { internalComment: 'Why?' }, author, 'now')
    ).toEqual({
      kind: 'open',
      grade: { ...grade, internalComment: 'Why?', updatedAt: 'now', updatedBy: author },
    })
  })

  it('starts a first grade from nothing given', () => {
    // A comment is all there is so far
    expect(applyGradeChange(UNGRADED, { internalComment: 'Later.' }, GRADER, 'now')).toEqual({
      kind: 'open',
      grade: {
        mark: null,
        help: 0,
        internalComment: 'Later.',
        updatedAt: 'now',
        updatedBy: GRADER,
      },
    })
  })

  it('turns final with the change making it so, and stays final through any other', () => {
    // A graded 5
    const grade = gradeOf({ mark: 5 })

    // Made final
    expect(applyGradeChange({ kind: 'open', grade }, { isFinal: true }, GRADER, 'now').kind).toBe(
      'final'
    )

    // A final grade's comment changed, which leaves it final
    expect(
      applyGradeChange({ kind: 'final', grade }, { internalComment: 'Fine.' }, GRADER, 'now').kind
    ).toBe('final')
  })
})
