import { describe, expect, it } from 'vitest'

import { diffMarkdownLines } from '../line-diff'

/**
 * Writes a comparison of two texts down compactly, one line per entry.
 *
 * @param before - The older text.
 * @param after - The newer text.
 *
 * @returns Each line behind a sign: a space where both hold it, `+` where added, `-` where removed.
 */
function signedDiff(before: string, after: string): string[] {
  // The sign standing for each kind of change
  const signs = { same: ' ', added: '+', removed: '-' }

  // Every line behind its sign
  return diffMarkdownLines(before, after).map(({ kind, text }) => `${signs[kind]}${text}`)
}

describe('diffMarkdownLines', () => {
  it('reads a reworded line as the old one removed and then the new one added', () => {
    // Compare two texts differing inside one line
    expect(signedDiff('- **2:** a\n- **1:** b', '- **3:** a\n- **1:** b')).toEqual([
      '-- **2:** a',
      '+- **3:** a',
      ' - **1:** b',
    ])
  })

  it('takes no notice of blank lines and trailing spaces', () => {
    // Compare two texts laid out differently
    expect(signedDiff('one\n\ntwo  \n', '\none\ntwo')).toEqual([' one', ' two'])
  })

  it('keeps a list item wrapped onto indented lines as one line, a nested one apart', () => {
    // Compare two texts differing in the second line of a wrapped item
    expect(signedDiff('- a\n  b\n  - c', '- a\n  d\n  - c')).toEqual([
      '-- a\n  b',
      '+- a\n  d',
      '   - c',
    ])
  })

  it('keeps a display formula over several lines as one line', () => {
    // Compare two texts whose formula changed on its middle line, blank line and all
    expect(signedDiff('$$\na\n\n+ b\n$$\nend', '$$\na\n\n+ c\n$$\nend')).toEqual([
      '-$$\na\n\n+ b\n$$',
      '+$$\na\n\n+ c\n$$',
      ' end',
    ])
  })
})
