import { describe, expect, it } from 'vitest'

import type { ProblemSource } from '../types/problem-api-types'
import { problemSourceName } from '../utils/problem-source-name'

/** A problem from a competition three levels deep, its season named by an edition. */
const SOURCE: ProblemSource = {
  season: { slug: '76', displayName: 'Edition 76', fullName: null },
  startYear: 2026,
  competition: [
    { slug: 'csmo', displayName: 'CSMO', fullName: null },
    { slug: 'csmo-a', displayName: 'A', fullName: null },
    { slug: 'csmo-a-d', displayName: 'Domáce kolo', fullName: null },
  ],
  number: 4,
}

describe('problemSourceName', () => {
  it('names the school year, the levels outermost first, then the number', () => {
    // The whole name
    expect(problemSourceName(SOURCE)).toBe('26/27 › CSMO › A › Domáce kolo › 4')
  })
})
