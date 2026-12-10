import { describe, expect, it } from 'vitest'

import { renderMarkdown } from '../../__tests__/support/render-markdown'

/**
 * The operands typed arithmetic is made of: numbers, words of any alphabet, powers, a factorial, a percent and
 * bracketed terms.
 */
const OPERANDS = [
  '2',
  '12',
  '3,5',
  '3.14',
  'x',
  'ab',
  'šesť',
  'x^2',
  '2^10',
  '5!',
  'x_1',
  '10%',
  'π',
  '√2',
  '(a+b)',
  '(2x-1)',
  '[a+b]',
  '{a}',
  'f(x)',
]

/**
 * The marks a product or a power is written with.
 */
const SIGNS = ['*', '**', '_']

describe('remarkOperandAwareEmphasis', () => {
  it('keeps any chain of three typed operands as typed, whichever sign joins them', async () => {
    // The chains which came out emphasised or changed
    const failures: string[] = []

    // Every chain of three operands joined by one sign with no space around it, the middle operand touched by a
    // mark on both sides
    for (const sign of SIGNS) {
      // Each operand to start a chain
      for (const left of OPERANDS) {
        // Each operand in the middle
        for (const middle of OPERANDS) {
          // Each operand to end a chain
          for (const right of ['2', 'x', '(a+b)']) {
            // The chain, as a student types it
            const source = `${left}${sign}${middle}${sign}${right}`

            // The chain rendered, where only the paragraph around it is wanted
            const html = await renderMarkdown(source)

            // A chain which comes out as anything but its own paragraph is a failure
            if (html !== `<p>${source}</p>`) failures.push(source)
          }
        }
      }
    }

    // No chain came out emphasised or changed
    expect(failures).toEqual([])
  })

  it('keeps a product of formulas as typed', async () => {
    // Three inline formulas, a mark between each pair
    const html = await renderMarkdown('Take $x$*$y$*$z$.')

    // The marks stay between the formulas
    expect(html).not.toContain('<em>')
  })

  it('formats a phrase at its edges', async () => {
    // Italics, bold and both, in a gap, in brackets and in quotes, before a comma and a full stop
    const html = await renderMarkdown(
      'Start *italic*, **bold** and ***both***. (*in brackets*) "*quoted*" end.'
    )

    // Each phrase emphasised
    expect(html).toBe(
      '<p>Start <em>italic</em>, <strong>bold</strong> and <em><strong>both</strong></em>. ' +
        '(<em>in brackets</em>) "<em>quoted</em>" end.</p>'
    )
  })

  it('formats a phrase starting or ending on a digit', async () => {
    // Italics and bold, each with a digit at an edge
    const html = await renderMarkdown('*Method 1*, then *2. step* and **5 points**')

    // All three emphasised
    expect(html).toBe(
      '<p><em>Method 1</em>, then <em>2. step</em> and <strong>5 points</strong></p>'
    )
  })

  it('formats a phrase at the start of a line', async () => {
    // A phrase opening the second line of a message, the mark right after a line break
    const html = await renderMarkdown('one\n*two* and **three**\n**four**')

    // The phrases emphasised, the lines kept apart
    expect(html).toBe(
      '<p>one<br>\n<em>two</em> and <strong>three</strong><br>\n<strong>four</strong></p>'
    )
  })

  it('formats only the phrase when a product stands beside it', async () => {
    // A phrase and a product in one line
    const html = await renderMarkdown('Take *this* but keep 3*4*5 as typed.')

    // The phrase emphasised, the product as typed
    expect(html).toBe('<p>Take <em>this</em> but keep 3*4*5 as typed.</p>')
  })

  it('lets a phrase end inside a word, though not start there', async () => {
    // Italics ending where a word goes on, and bold written from the middle of a word
    const html = await renderMarkdown('*under*stand and ab**cd**ef')

    // The first emphasised, the second as typed
    expect(html).toBe('<p><em>under</em>stand and ab**cd**ef</p>')
  })

  it('formats a mark between a closing bracket and punctuation', async () => {
    // A bold full stop after a bracket, then a phrase before a footnote mark
    const html = await renderMarkdown('Lemma (A)**.** *Claim*[^1]')

    // Both emphasised, the footnote mark left to its own syntax
    expect(html).toBe('<p>Lemma (A)<strong>.</strong> <em>Claim</em>[^1]</p>')
  })

  it('reads underscores by the same rule', async () => {
    // A name with underscores, a bracketed pair, and a phrase
    const html = await renderMarkdown('S_KC and (a)_(b)_(c) and _it_')

    // Only the phrase emphasised
    expect(html).toBe('<p>S_KC and (a)_(b)_(c) and <em>it</em></p>')
  })

  it('leaves a list item and a link label to the same rule', async () => {
    // A list whose second item holds a product, and a link labelled with a phrase
    const html = await renderMarkdown('* item *one*\n* item 2*3*4\n\n[*link*](https://example.com)')

    // The phrases emphasised, the product as typed
    expect(html).toBe(
      '<ul>\n<li>item <em>one</em></li>\n<li>item 2*3*4</li>\n</ul>\n' +
        '<p><a href="https://example.com"><em>link</em></a></p>'
    )
  })
})
