import { describe, expect, it } from 'vitest'

import { scoreAt, stepScore } from '../rating-scale'

describe('scoreAt', () => {
  it('gives the half below a whole score for the left half of its cell of the bar, and the score for the right', () => {
    // Either half of the fourth fifth of a bar up to 5
    expect([scoreAt(0.65, 5), scoreAt(0.75, 5)]).toEqual([3.5, 4])
  })

  it('keeps a press on the line between two steps on the lower one', () => {
    // The line between 2 and 2.5 on a bar up to 5
    expect(scoreAt(0.4, 5)).toBe(2)
  })

  it('gives the lowest score for anywhere in the first cell, the left edge too', () => {
    // The left edge, and the left half of the first fifth, of a bar up to 5
    expect([scoreAt(0, 5), scoreAt(0.05, 5)]).toEqual([1, 1])
  })

  it('cuts a bar into as many cells as its scale has whole scores, the right end giving the top', () => {
    // Three quarters along and the right end of a bar up to 6
    expect([scoreAt(0.75, 6), scoreAt(1, 6)]).toEqual([4.5, 6])
  })
})

describe('stepScore', () => {
  it('lands on a tenth however many tenths it has moved through', () => {
    // A tenth up from 3.5 and from 3.6, then half a score up from 3.7, where adding 0.1 to 3.6
    // gives 3.7000000000000002
    expect([stepScore(3.5, 1, 5), stepScore(3.6, 1, 5), stepScore(3.7, 5, 5)]).toEqual([
      3.6, 3.7, 4.2,
    ])
  })

  it('moves no score up onto the lowest, and leaves it none moving down', () => {
    // Up and down from no score
    expect([stepScore(null, 1, 5), stepScore(null, -1, 5)]).toEqual([1, null])
  })

  it("stops a score at its own scale's top", () => {
    // Half a score up from 4.8 on a scale up to 5 and on one up to 6
    expect([stepScore(4.8, 5, 5), stepScore(4.8, 5, 6)]).toEqual([5, 5.3])
  })
})
