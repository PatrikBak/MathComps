/**
 * Tests for the pre-grading render check: which texts of a results file it names.
 */

import { describe, expect, it } from 'vitest'
import { ZodError } from 'zod'

import { findUnrenderedTexts } from '../validate-pre-grading'

/** Math that fails to render: a fraction with no denominator. */
const BROKEN = '$\\frac{1}$'

describe('findUnrenderedTexts', () => {
  it('names every text that fails by its proposal and field', async () => {
    // A file with the broken math in each kind of text, beside a sound line
    const json = JSON.stringify({
      scheme: BROKEN,
      proposals: [
        {
          entryId: 'entry',
          summary: BROKEN,
          needsDecision: BROKEN,
          feedbackIdeas: BROKEN,
          theirWork: [{ text: 'Fine $a + b$' }, { text: BROKEN }],
          help: [{ text: BROKEN }],
          missing: [{ text: BROKEN }],
          remarks: [{ text: BROKEN }],
        },
      ],
    })

    // Run the check
    const findings = await findUnrenderedTexts(json)

    // Every broken text, the sound one left out
    expect(findings.map(({ entryId, field }) => [entryId, field])).toEqual([
      [null, 'scheme'],
      ['entry', 'summary'],
      ['entry', 'needsDecision'],
      ['entry', 'feedbackIdeas'],
      ['entry', 'theirWork[1].text'],
      ['entry', 'help[0].text'],
      ['entry', 'missing[0].text'],
      ['entry', 'remarks[0].text'],
    ])
  })

  it('refuses a property whose text it would leave unchecked', async () => {
    // A proposal with a text under a name the check doesn't know
    const json = JSON.stringify({
      scheme: 'Sound',
      proposals: [
        {
          entryId: 'entry',
          summary: 'Sound',
          advice: BROKEN,
          theirWork: [],
          help: [],
          missing: [],
          remarks: [],
        },
      ],
    })

    // Refused whole, so it never reads as clean
    await expect(findUnrenderedTexts(json)).rejects.toThrow(ZodError)
  })

  it('reads a command whose backslash was left single the way the upload does', async () => {
    // Plain JSON takes `\f` and `\t` for control characters, which fails the sound fraction and passes the
    // bare `\text`
    const json = String.raw`{
      "scheme": "$\frac{1}{2}$",
      "proposals": [
        {
          "entryId": "entry",
          "summary": "$a \text$",
          "theirWork": [],
          "help": [],
          "missing": [],
          "remarks": []
        }
      ]
    }`

    // Run the check
    const findings = await findUnrenderedTexts(json)

    // Only the command which is broken as written
    expect(findings.map(({ field }) => field)).toEqual(['summary'])
  })
})
