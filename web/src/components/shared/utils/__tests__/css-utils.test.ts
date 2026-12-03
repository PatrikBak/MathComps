import { describe, expect, it } from 'vitest'

import { cssString } from '../css-utils'

describe('cssString', () => {
  it.each([
    ['a slug as it is', 'filler-problem-1', '"filler-problem-1"'],
    ['a quote and a backslash behind a backslash', 'a"b\\c', '"a\\"b\\\\c"'],
    ['a NULL as the replacement character', 'a\u0000b', '"a\uFFFDb"'],
    ['the last control before the space as its code in hex', '\u001F', '"\\1f "'],
    ['a space as it is', ' ', '" "'],
    ['the delete character as its code in hex', '\u007F', '"\\7f "'],
  ])('writes %s', (_description, value, written) => {
    // The value as a CSS string
    const result = cssString(value)

    // The CSS string in the expected form
    expect(result).toBe(written)
  })
})
