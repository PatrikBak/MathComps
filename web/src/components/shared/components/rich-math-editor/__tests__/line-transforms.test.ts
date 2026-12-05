import { describe, expect, it } from 'vitest'

import {
  handleListContinuation,
  insertBlockCode,
  insertBlockMath,
  insertHeading,
  insertLinePrefix,
  insertSpoiler,
} from '../utils/line-transforms'
import { createContext, mockLabels } from './support/edit-context'

describe('insertLinePrefix', () => {
  it('prefixes the line when the caret is at its start', () => {
    // A caret before a word
    const context = createContext('hello', 0)

    // Quote the caret's line
    const result = insertLinePrefix(context, '> ')

    // The line is quoted, with the caret at its end
    expect(result).toEqual({ newText: '> hello', cursorPosition: 7 })
  })

  it('prefixes the whole line when the caret is mid-line', () => {
    // A caret between two words
    const context = createContext('hello world', 6)

    // Make the caret's line a bullet
    const result = insertLinePrefix(context, '- ')

    // The whole line takes the marker, unsplit
    expect(result).toEqual({ newText: '- hello world', cursorPosition: 13 })
  })

  it('prefixes every line of a selection', () => {
    // Three lines, all selected
    const context = createContext('line1\nline2\nline3', 0, 17)

    // Quote the selection
    const result = insertLinePrefix(context, '> ')

    // Each line is quoted
    expect(result).toEqual({ newText: '> line1\n> line2\n> line3', cursorPosition: 23 })
  })

  it('prefixes only the second line when the caret starts it', () => {
    // A caret right after the first line's newline
    const context = createContext('first\nsecond', 6)

    // Make the caret's line a bullet
    const result = insertLinePrefix(context, '- ')

    // The first line stays as it was
    expect(result).toEqual({ newText: 'first\n- second', cursorPosition: 14 })
  })

  it('prefixes whole lines when the selection starts and ends mid-line', () => {
    // A selection from the middle of one line to the middle of the next
    const context = createContext('line 1 text\nline 2 text', 7, 16)

    // Quote the selection
    const result = insertLinePrefix(context, '> ')

    // Both lines are quoted whole
    expect(result).toEqual({ newText: '> line 1 text\n> line 2 text', cursorPosition: 27 })
  })

  it('leaves the next line alone when the selection ends right after a newline', () => {
    // The first line selected with its newline, as a drag to the next line's start selects it
    const context = createContext('a\nb', 0, 2)

    // Quote the selection
    const result = insertLinePrefix(context, '> ')

    // Only the first line is quoted
    expect(result).toEqual({ newText: '> a\nb', cursorPosition: 3 })
  })

  it.each([
    { kind: 'quote', prefix: '> ' },
    { kind: 'list', prefix: '- ' },
  ])(
    'prefixes only the empty first line as a $kind when the caret sits at 0 before a newline',
    ({ prefix }) => {
      // A caret at the very start, before an empty first line
      const context = createContext('\n', 0)

      // Prefix the caret's line
      const result = insertLinePrefix(context, prefix)

      // The first line takes the prefix, the newline after it stays as it was
      expect(result).toEqual({ newText: `${prefix}\n`, cursorPosition: prefix.length })
    }
  )
})

describe('insertHeading', () => {
  it('fills an empty text with a selected placeholder heading', () => {
    // An empty editor
    const context = createContext('', 0)

    // Insert a heading
    const result = insertHeading(context, mockLabels)

    // The placeholder sits after the marker, selected
    expect(result).toEqual({ newText: '### Heading', cursorPosition: 4, selectionEnd: 11 })
  })

  it('fills the empty first line when the caret sits at 0 before a newline', () => {
    // A caret at the very start, before an empty first line
    const context = createContext('\n', 0)

    // Turn the caret's line into a heading
    const result = insertHeading(context, mockLabels)

    // The first line holds the heading with its placeholder selected, the newline stays after it
    expect(result).toEqual({ newText: '### Heading\n', cursorPosition: 4, selectionEnd: 11 })
  })

  it('marks a line with text and selects nothing', () => {
    // A line of text, all selected
    const context = createContext('My Title', 0, 8)

    // Turn it into a heading
    const result = insertHeading(context, mockLabels)

    // The text becomes the heading, with the caret at its end
    expect(result).toEqual({ newText: '### My Title', cursorPosition: 12 })
  })

  it('marks every selected line', () => {
    // Two lines, both selected
    const context = createContext('Line 1\nLine 2', 0, 13)

    // Turn them into headings
    const result = insertHeading(context, mockLabels)

    // Each line is a heading
    expect(result).toEqual({ newText: '### Line 1\n### Line 2', cursorPosition: 21 })
  })

  it('marks several selected blank lines without a placeholder', () => {
    // Two blank lines, both selected
    const context = createContext('\n\n', 0, 2)

    // Turn them into headings
    const result = insertHeading(context, mockLabels)

    // Each line takes the marker, and both line breaks stay
    expect(result).toEqual({ newText: '### \n### \n', cursorPosition: 9 })
  })
})

describe('insertBlockMath', () => {
  it('fills an empty text with a selected placeholder formula', () => {
    // An empty editor
    const context = createContext('', 0)

    // Insert display math
    const result = insertBlockMath(context)

    // The placeholder sits between the fences, selected, with nothing after the closing one
    expect(result).toEqual({ newText: '$$\nx^2\n$$', cursorPosition: 3, selectionEnd: 6 })
  })

  it('starts a new line when the caret is mid-line', () => {
    // A caret at the end of a line of text
    const context = createContext('text', 4)

    // Insert display math
    const result = insertBlockMath(context)

    // The block opens on a line of its own
    expect(result).toEqual({ newText: 'text\n$$\nx^2\n$$', cursorPosition: 8, selectionEnd: 11 })
  })

  it('ends its line when text follows the caret', () => {
    // A caret between a word and the text after it
    const context = createContext('a b', 1)

    // Insert display math
    const result = insertBlockMath(context)

    // The closing fence ends its line, and the rest of the text follows on the next one
    expect(result).toEqual({ newText: 'a\n$$\nx^2\n$$\n b', cursorPosition: 5, selectionEnd: 8 })
  })

  it('wraps the selection and selects nothing', () => {
    // A formula, all selected
    const context = createContext('x + y = z', 0, 9)

    // Turn it into display math
    const result = insertBlockMath(context)

    // The formula sits between the fences, with the caret at its start
    expect(result).toEqual({ newText: '$$\nx + y = z\n$$', cursorPosition: 3 })
  })

  it('leaves no blank line when the selection ends with a newline', () => {
    // The first line selected with its newline
    const context = createContext('abc\ndef', 0, 4)

    // Turn it into display math
    const result = insertBlockMath(context)

    // The closing fence follows the formula directly, and the next line stays after it
    expect(result).toEqual({ newText: '$$\nabc\n$$\ndef', cursorPosition: 3 })
  })
})

describe('insertBlockCode', () => {
  it('fills an empty text with a selected placeholder code block', () => {
    // An empty editor
    const context = createContext('', 0)

    // Insert a code block
    const result = insertBlockCode(context)

    // The placeholder sits between the backtick fences, selected
    expect(result).toEqual({ newText: '```\ncode\n```', cursorPosition: 4, selectionEnd: 8 })
  })
})

describe('insertSpoiler', () => {
  it('starts a new line and selects the placeholder when the caret is mid-line', () => {
    // A caret at the end of a word
    const context = createContext('text', 4)

    // Insert a spoiler
    const result = insertSpoiler(context, mockLabels)

    // The block opens on a line of its own, with its placeholder selected
    expect(result).toEqual({
      newText: 'text\n:::spoiler[Hidden text]\nhidden content\n:::',
      cursorPosition: 29,
      selectionEnd: 43,
    })
  })

  it('hides the selection and selects nothing', () => {
    // A whole line selected
    const context = createContext('hidden secret', 0, 13)

    // Hide it in a spoiler
    const result = insertSpoiler(context, mockLabels)

    // The line sits inside the block, with the caret at its start
    expect(result).toEqual({
      newText: ':::spoiler[Hidden text]\nhidden secret\n:::',
      cursorPosition: 24,
    })
  })

  it('closes the block on a line of its own when text follows the caret', () => {
    // A caret at the start of a line of text
    const context = createContext('Proof follows', 0)

    // Insert a spoiler
    const result = insertSpoiler(context, mockLabels)

    // The closing fence ends its line, so the text after it stays outside the spoiler
    expect(result).toEqual({
      newText: ':::spoiler[Hidden text]\nhidden content\n:::\nProof follows',
      cursorPosition: 24,
      selectionEnd: 38,
    })
  })
})

describe('handleListContinuation', () => {
  describe('unordered lists (- or *)', () => {
    it('continues a list from an item with content', () => {
      // A caret at the end of a bullet item
      const context = createContext('- item1', 7)

      // Press Enter
      const result = handleListContinuation(context)

      // A new bullet starts on the next line
      expect(result).toEqual({ newText: '- item1\n- ', cursorPosition: 10 })
    })

    it('exits the list from an empty bullet', () => {
      // A caret after a bullet with nothing in it
      const context = createContext('- ', 2)

      // Press Enter
      const result = handleListContinuation(context)

      // The bullet goes, leaving a blank line
      expect(result).toEqual({ newText: '\n', cursorPosition: 1 })
    })

    it('keeps the indent when continuing', () => {
      // A caret at the end of an indented bullet item
      const context = createContext('  - item', 8)

      // Press Enter
      const result = handleListContinuation(context)

      // The new bullet takes the same indent
      expect(result).toEqual({ newText: '  - item\n  - ', cursorPosition: 13 })
    })

    it('continues asterisk bullets', () => {
      // A caret at the end of an asterisk item
      const context = createContext('* item', 6)

      // Press Enter
      const result = handleListContinuation(context)

      // A new asterisk item starts
      expect(result).toEqual({ newText: '* item\n* ', cursorPosition: 9 })
    })

    it('continues an item on a later line', () => {
      // A caret at the end of a bullet below a line of text
      const context = createContext('first line\n- item', 17)

      // Press Enter
      const result = handleListContinuation(context)

      // A new bullet starts after the item
      expect(result).toEqual({ newText: 'first line\n- item\n- ', cursorPosition: 20 })
    })

    it('carries the text after the caret into the new item', () => {
      // A caret in the middle of an item's text
      const context = createContext('- foobar', 5)

      // Press Enter
      const result = handleListContinuation(context)

      // The item splits, and the rest of its text opens the new one
      expect(result).toEqual({ newText: '- foo\n- bar', cursorPosition: 8 })
    })

    it("opens an empty item above when the caret starts an item's text", () => {
      // A caret between the bullet and the item's text
      const context = createContext('- foo', 2)

      // Press Enter
      const result = handleListContinuation(context)

      // The bullet stays, and the text moves into a new item below it
      expect(result).toEqual({ newText: '- \n- foo', cursorPosition: 5 })
    })
  })

  describe('ordered lists (1., 2., etc)', () => {
    it('continues with the next number', () => {
      // A caret at the end of the first item
      const context = createContext('1. item', 7)

      // Press Enter
      const result = handleListContinuation(context)

      // The new item is numbered 2
      expect(result).toEqual({ newText: '1. item\n2. ', cursorPosition: 11 })
    })

    it('continues from any number', () => {
      // A caret at the end of the fifth item
      const context = createContext('5. fifth item', 13)

      // Press Enter
      const result = handleListContinuation(context)

      // The new item is numbered 6
      expect(result).toEqual({ newText: '5. fifth item\n6. ', cursorPosition: 17 })
    })

    it('keeps the indent when continuing', () => {
      // A caret at the end of an indented item
      const context = createContext('  1. indented', 13)

      // Press Enter
      const result = handleListContinuation(context)

      // The new item takes the same indent
      expect(result).toEqual({ newText: '  1. indented\n  2. ', cursorPosition: 19 })
    })

    it('exits the list from an empty numbered item', () => {
      // A caret after a number with nothing in it
      const context = createContext('1. ', 3)

      // Press Enter
      const result = handleListContinuation(context)

      // The number goes, leaving a blank line
      expect(result).toEqual({ newText: '\n', cursorPosition: 1 })
    })

    it('exits the list from an empty parenthesis-style item', () => {
      // A caret after a "1)" number with nothing in it
      const context = createContext('1) ', 3)

      // Press Enter
      const result = handleListContinuation(context)

      // The number goes, leaving a blank line
      expect(result).toEqual({ newText: '\n', cursorPosition: 1 })
    })
  })

  describe('blockquotes (>)', () => {
    it('continues a quote from a line with content', () => {
      // A caret at the end of a quote line
      const context = createContext('> quote', 7)

      // Press Enter
      const result = handleListContinuation(context)

      // A new quote line starts
      expect(result).toEqual({ newText: '> quote\n> ', cursorPosition: 10 })
    })

    it('exits the quote from an empty quote line', () => {
      // A caret after a quote marker with nothing in it
      const context = createContext('> ', 2)

      // Press Enter
      const result = handleListContinuation(context)

      // The marker goes, leaving a blank line
      expect(result).toEqual({ newText: '\n', cursorPosition: 1 })
    })

    it('leaves a blank line between the quote and the next paragraph', () => {
      // A caret on an empty quote line below a quoted one
      const context = createContext('> line 1\n> ', 11)

      // Press Enter
      const result = handleListContinuation(context)

      // The empty quote line turns blank, so the next paragraph starts outside the quote
      expect(result).toEqual({ newText: '> line 1\n\n', cursorPosition: 10 })
    })
  })

  describe('other lines', () => {
    it('leaves Enter alone on regular text', () => {
      // A caret at the end of plain text
      const context = createContext('regular text', 12)

      // Press Enter
      const result = handleListContinuation(context)

      // Nothing to continue
      expect(result).toBeNull()
    })

    it('leaves Enter alone when nothing precedes the caret on its line', () => {
      // A whole bullet item selected from its start
      const context = createContext('- item', 0, 6)

      // Press Enter
      const result = handleListContinuation(context)

      // Nothing before the caret marks a list
      expect(result).toBeNull()
    })
  })
})
