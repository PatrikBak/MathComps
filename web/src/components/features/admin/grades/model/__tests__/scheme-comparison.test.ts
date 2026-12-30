import { describe, expect, it } from 'vitest'

import { markRewordedLines } from '@/components/shared/components/rich-math-editor/utils/word-diff'

import { changedLinesWithPartOpenings, compareSchemes, schemeChangeId } from '../scheme-comparison'

/** The scheme a suggestion was made by. */
const SCHEME = {
  text: '**Full proof.**\n- **6:** a\n\n**Not finished.**\n- **2:** b\n- **1:** c',
  since: '2026-12-01T10:00:00Z',
}

/**
 * Compares a scheme with a later text of it, and reads what there is to show of the changes alone.
 *
 * @param text - The later text.
 * @param used - The older text.
 *
 * @returns The lines shown; none where nothing changed.
 */
function shownChangesOf(text: string, used: string = SCHEME.text): string[] {
  // The scheme against the later one
  const comparison = compareSchemes(
    { text: used, since: SCHEME.since },
    { text, since: '2026-12-02T10:00:00Z' }
  )

  // Nothing to show of an unchanged one
  if (comparison.kind === 'unchanged') return []

  // The text of each line picked
  return changedLinesWithPartOpenings(markRewordedLines(comparison.lines)).map((line) => line.text)
}

describe('compareSchemes', () => {
  it('counts a later scheme missing only a blank line as unchanged', () => {
    // Compare the scheme with itself, its blank line gone
    const comparison = compareSchemes(SCHEME, {
      text: SCHEME.text.replace('\n\n', '\n'),
      since: '2026-12-02T10:00:00Z',
    })

    // The suggestion's own scheme stands
    expect(comparison).toEqual({ kind: 'unchanged', scheme: SCHEME })
  })
})

describe('changedLinesWithPartOpenings', () => {
  it('keeps the opening of a changed part only, without its unchanged lines', () => {
    // A scheme which gained a line in its second part alone
    const shown = shownChangesOf(`${SCHEME.text}\n- **0:** nothing said`)

    // The part's opening and the new line
    expect(shown).toEqual(['**Not finished.**', '- **0:** nothing said'])
  })

  it('keeps the opening of a changed part when the next opening is replaced', () => {
    // A scheme with a line added to its first part, and its second part opened otherwise
    const shown = shownChangesOf(
      SCHEME.text
        .replace('- **6:** a', '- **6:** a\n- **5:** e')
        .replace('**Not finished.**', 'Half way there.')
    )

    // The first part still says what its new line is, the struck opening coming ahead of what came
    expect(shown).toEqual(['**Full proof.**', '**Not finished.**', '- **5:** e', 'Half way there.'])
  })

  it('keeps the opening of a part whose line was only reworded or only went', () => {
    // A mark changed in the second part
    expect(shownChangesOf(SCHEME.text.replace('- **2:** b', '- **3:** b'))).toEqual([
      '**Not finished.**',
      '- **<del>2</del> <ins>3</ins>:** b',
    ])

    // A line taken from the second part
    expect(shownChangesOf(SCHEME.text.replace('\n- **1:** c', ''))).toEqual([
      '**Not finished.**',
      '- **1:** c',
    ])
  })

  it('brings no heading of the part above a part which went whole', () => {
    // The second part taken out
    const shown = shownChangesOf(SCHEME.text.slice(0, SCHEME.text.indexOf('\n\n')))

    // Its own lines and no other
    expect(shown).toEqual(['**Not finished.**', '- **2:** b', '- **1:** c'])
  })

  it('keeps every heading stacked over a change, and the line it is nested under', () => {
    // A part with a heading over its heading, and a nested route
    const used = '**Part (b).**\n**Route 1.**\n- **6:** any of:\n  - x'

    // The nested line changed
    expect(shownChangesOf(used.replace('- x', '- y'), used)).toEqual([
      '**Part (b).**',
      '**Route 1.**',
      '- **6:** any of:',
      '  - x',
      '  - y',
    ])
  })

  it('takes a paragraph as part of the heading above it', () => {
    // A part ending in a sentence of its own
    const used = '**Full proof.**\n- **6:** a\nAlso complete here.'

    // The sentence reworded
    expect(shownChangesOf(used.replace('here', 'there'), used)).toEqual([
      '**Full proof.**',
      'Also complete <del>here</del> <ins>there</ins>.',
    ])
  })
})

describe('schemeChangeId', () => {
  it('tells apart the same later scheme reached from two suggestions', () => {
    // One later scheme
    const newerScheme = { text: 'c', since: '2026-12-02T10:00:00Z' }

    // The change seen from the scheme
    const fromScheme = schemeChangeId(compareSchemes(SCHEME, newerScheme))

    // The change seen from an older one
    const fromOlder = schemeChangeId(
      compareSchemes({ text: 'a', since: '2026-11-30T10:00:00Z' }, newerScheme)
    )

    // Two changes, not one
    expect(fromOlder).not.toBe(fromScheme)
  })
})
