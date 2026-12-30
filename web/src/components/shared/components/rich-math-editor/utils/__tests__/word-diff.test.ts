import { describe, expect, it } from 'vitest'

import { diffMarkdownLines } from '../line-diff'
import { markRewordedLines } from '../word-diff'

/**
 * Compares two texts and writes down what is shown, one entry per line.
 *
 * @param before - The older text.
 * @param after - The newer text.
 *
 * @returns Each shown line behind its kind.
 */
function shown(before: string, after: string): string[] {
  // Every shown line behind its kind
  return markRewordedLines(diffMarkdownLines(before, after)).map(
    ({ kind, text }) => `${kind}: ${text}`
  )
}

describe('markRewordedLines', () => {
  it('writes a reworded line once, the word it lost before the one it gained', () => {
    // Compare two lines differing in one word
    expect(shown('- **1:** with a reason.', '- **1:** with its reason.')).toEqual([
      'merged: - **1:** with <del>a</del> <ins>its</ins> reason.',
    ])
  })

  it('pairs each old line with its new one, past a line which only came', () => {
    // Compare two parts where two lines were reworded and one was put between them
    expect(
      shown(
        '- 1: n is odd, with a reason.\n- 1: built by adding points, nothing more.',
        '- 1: n is odd, with its reason.\n- 1: ends of one colour counted.\n- 0: built by adding points, nothing more.'
      )
    ).toEqual([
      'merged: - 1: n is odd, with <del>a</del> <ins>its</ins> reason.',
      'added: - 1: ends of one colour counted.',
      'merged: - <del>1</del> <ins>0</ins>: built by adding points, nothing more.',
    ])
  })

  it('takes a formula as one word', () => {
    // Compare two lines whose formula differs inside
    expect(shown('Has $\\frac{3n}{2}$ streets.', 'Has $\\frac{3n+3}{2}$ streets.')).toEqual([
      'merged: Has <del>$\\frac{3n}{2}$</del> <ins>$\\frac{3n+3}{2}$</ins> streets.',
    ])
  })

  it('marks words changed side by side as one stretch, leaving emphasis marks outside', () => {
    // Compare two lines whose bold ending was rewritten
    expect(
      shown('All of the proof is **not shown here**.', 'All of the proof is **never reached**.')
    ).toEqual([
      'merged: All of the proof is **<del>not shown here</del> <ins>never reached</ins>**.',
    ])
  })

  it('leaves two lines with little in common as one gone and one come', () => {
    // Compare a text with one saying something else
    expect(shown('- The pair is counted.', '- Nothing about parity is said at all.')).toEqual([
      'removed: - The pair is counted.',
      'added: - Nothing about parity is said at all.',
    ])
  })

  it('keeps the old words in their order where words moved around a space', () => {
    // Compare two answers whose ending was turned around
    expect(
      shown('It states the answer without proof', 'It gives only the answer, no proof')
    ).toEqual([
      'merged: It <del>states</del> <ins>gives only</ins> the answer <del>without</del> <ins>, no</ins> proof',
    ])
  })

  it('shows two lines whole where their markup differs', () => {
    // Compare a line which lost its bold
    expect(shown('- **Case A** holds.', '- Case B holds.')).toEqual([
      'removed: - **Case A** holds.',
      'added: - Case B holds.',
    ])

    // Compare a line whose condition turned round
    expect(shown('Only for n > 5 it holds.', 'Only for n < 5 it holds.')).toEqual([
      'removed: Only for n > 5 it holds.',
      'added: Only for n < 5 it holds.',
    ])
  })

  it('pairs an old line with the closest new one, past a likeness which came first', () => {
    // Compare a line with a text which gained a similar one above its new wording
    expect(
      shown(
        'It proves the odd case fully.',
        'It proves the even case fully.\nIt proves the odd case fully, with care.'
      )
    ).toEqual([
      'added: It proves the even case fully.',
      'merged: It proves the odd case fully<ins>, with care</ins>.',
    ])
  })
})
