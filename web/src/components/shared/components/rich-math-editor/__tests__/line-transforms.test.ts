import { describe, expect, it } from 'vitest'

import {
  handleListContinuation,
  insertBlockCode,
  insertBlockMath,
  insertHeading,
  insertLinePrefix,
} from '../utils/line-transforms'
import { createContext, mockLabels } from './support/edit-context'

describe('insertLinePrefix', () => {
  it('adds prefix at line start', () => {
    const context = createContext('hello', 0, 0)
    const result = insertLinePrefix(context, '> ')
    expect(result.newText).toBe('> hello')
  })

  it('prefixes current line when cursor is mid-line', () => {
    const context = createContext('hello world', 6, 6)
    const result = insertLinePrefix(context, '- ')
    // Changed behavior: prefixes the whole line instead of splitting it
    expect(result.newText).toBe('- hello world')
  })

  it('prefixes each line of selection', () => {
    const context = createContext('line1\nline2\nline3', 0, 17)
    const result = insertLinePrefix(context, '> ')
    expect(result.newText).toBe('> line1\n> line2\n> line3')
  })

  it('handles cursor at beginning of second line', () => {
    const context = createContext('first\nsecond', 6, 6)
    const result = insertLinePrefix(context, '- ')
    expect(result.newText).toBe('first\n- second')
  })

  it('prefixes each line properly even when selection starts/ends mid-line', () => {
    const text = 'line 1 text\nline 2 text'
    // Select from "text" on line 1 to "line" on line 2
    // "line 1 " length is 7. Start at 7.
    // "text\nline" length is 4+1+4 = 9. End at 16.
    const context = createContext(text, 7, 16)
    const result = insertLinePrefix(context, '> ')
    expect(result.newText).toBe('> line 1 text\n> line 2 text')
  })
})

describe('insertHeading', () => {
  it('inserts h3 heading with placeholder', () => {
    const context = createContext('', 0, 0)
    const result = insertHeading(context, mockLabels)
    expect(result.newText).toBe('### Heading')
    expect(result.cursorPosition).toBe(4) // after '### '
    expect(result.selectionEnd).toBe(11) // end of 'Heading'
  })

  it('prefixes selected text on the line', () => {
    const context = createContext('My Title', 0, 8)
    const result = insertHeading(context, mockLabels)
    expect(result.newText).toBe('### My Title')
    expect(result.cursorPosition).toBe(12) // At the end of the line
    expect(result.selectionEnd).toBeUndefined()
  })

  it('prefixes current line when cursor is mid-line', () => {
    const context = createContext('text here', 5, 5)
    const result = insertHeading(context, mockLabels)
    expect(result.newText).toBe('### text here')
    // cursor at end of line: '### text here' length is 13
    expect(result.cursorPosition).toBe(13)
  })

  it('prefixes multiple lines', () => {
    const context = createContext('Line 1\nLine 2', 0, 13)
    const result = insertHeading(context, mockLabels)
    expect(result.newText).toBe('### Line 1\n### Line 2')
  })

  it('prefixes multiple lines even if some are empty', () => {
    const context = createContext('Line 1\n\nLine 2', 0, 14)
    const result = insertHeading(context, mockLabels)
    // insertLinePrefix will add prefix to empty line too -> "### "
    expect(result.newText).toBe('### Line 1\n### \n### Line 2')
  })
})

describe('insertBlockMath', () => {
  it('inserts block math with placeholder when nothing selected', () => {
    const context = createContext('text', 4, 4)
    const result = insertBlockMath(context)
    expect(result.newText).toContain('$$')
    expect(result.newText).toContain('x^2') // placeholder
    expect(result.newText.match(/\$\$/g)?.length).toBe(2) // opening and closing
    expect(result.selectionEnd).toBeDefined() // should have selection for placeholder
  })

  it('wraps selected text in block math without selection bounds', () => {
    const context = createContext('x + y = z', 0, 9)
    const result = insertBlockMath(context)
    expect(result.newText).toContain('x + y = z')
    expect(result.newText).toContain('$$')
    expect(result.selectionEnd).toBeUndefined() // no selection when text already selected
  })

  it('selects placeholder text for immediate replacement', () => {
    const context = createContext('', 0, 0)
    const result = insertBlockMath(context)
    // Should contain placeholder 'x^2'
    // No trailing newline because isAtEnd is true (empty string)
    expect(result.newText).toBe('$$\nx^2\n$$')
    // cursorPosition should be at start of 'x^2', selectionEnd at end of 'x^2'
    expect(result.cursorPosition).toBe(3) // after '$$\n'
    expect(result.selectionEnd).toBe(6) // end of 'x^2'
  })
})

describe('insertBlockCode', () => {
  it('inserts fenced code block with placeholder when nothing selected', () => {
    const context = createContext('text', 4, 4)
    const result = insertBlockCode(context)
    expect(result.newText).toContain('```')
    expect(result.newText).toContain('code') // placeholder
    expect(result.newText.match(/```/g)?.length).toBe(2)
    expect(result.selectionEnd).toBeDefined() // should have selection for placeholder
  })

  it('wraps selected text in code block without selection bounds', () => {
    const context = createContext('const x = 1', 0, 11)
    const result = insertBlockCode(context)
    expect(result.newText).toContain('const x = 1')
    expect(result.newText).toContain('```')
    expect(result.selectionEnd).toBeUndefined() // no selection when text already selected
  })

  it('selects placeholder text for immediate replacement', () => {
    const context = createContext('', 0, 0)
    const result = insertBlockCode(context)
    // Should contain placeholder 'code'
    // No trailing newline because isAtEnd is true (empty string)
    expect(result.newText).toBe('```\ncode\n```')
    // cursorPos should be at start of 'code', selectionEnd at end of 'code'
    expect(result.cursorPosition).toBe(4) // after '```\n'
    expect(result.selectionEnd).toBe(8) // end of 'code'
  })
})

describe('handleListContinuation', () => {
  describe('unordered lists (- or *)', () => {
    it('continues list when line has content', () => {
      // "- item1|" -> Enter -> "- item1\n- |"
      const context = createContext('- item1', 7, 7)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('- item1\n- ')
    })

    it('exits list when line is empty bullet', () => {
      // "- |" -> Enter -> "|" (removes the "- ")
      const context = createContext('- ', 2, 2)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('\n')
    })

    it('preserves indentation when continuing', () => {
      const context = createContext('  - item', 8, 8)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('  - item\n  - ')
    })

    it('works with asterisk bullets', () => {
      const context = createContext('* item', 6, 6)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('* item\n* ')
    })

    it('handles multiline context', () => {
      const context = createContext('first line\n- item', 17, 17)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('first line\n- item\n- ')
    })
  })

  describe('ordered lists (1., 2., etc)', () => {
    it('increments number when continuing', () => {
      // "1. item|" -> Enter -> "1. item\n2. |"
      const context = createContext('1. item', 7, 7)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('1. item\n2. ')
    })

    it('exits list when line is empty number', () => {
      // "1. |" -> Enter -> "|"
      const context = createContext('1. ', 3, 3)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('\n')
    })

    it('increments from any number', () => {
      const context = createContext('5. fifth item', 13, 13)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('5. fifth item\n6. ')
    })

    it('preserves indentation', () => {
      const context = createContext('  1. indented', 13, 13)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('  1. indented\n  2. ')
    })

    it('exits list when line is empty parenthesis-style number', () => {
      // "1) |" -> Enter -> "|"
      const context = createContext('1) ', 3, 3)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('\n')
    })
  })

  describe('blockquotes (>)', () => {
    it('continues blockquote when line has content', () => {
      // "> quote|" -> Enter -> "> quote\n> |"
      const context = createContext('> quote', 7, 7)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('> quote\n> ')
    })

    it('exits blockquote when line is empty', () => {
      // "> |" -> Enter -> "\n|" (adds a newline to break out of blockquote)
      const context = createContext('> ', 2, 2)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('\n')
      expect(result!.cursorPosition).toBe(1)
    })

    it('creates a new paragraph when exiting blockquote to ensure separation', () => {
      // "> line 1\n> |" -> Enter -> "> line 1\n\n|"
      // This ensures that the new text is not treated as part of the blockquote
      const context = createContext('> line 1\n> ', 11, 11)
      const result = handleListContinuation(context)

      expect(result).not.toBeNull()
      expect(result!.newText).toBe('> line 1\n\n')
      // lineStart is 9 (after first newline), so cursor should be at 10
      expect(result!.cursorPosition).toBe(10)
    })

    it('handles multiline blockquotes', () => {
      const context = createContext('> first\n> second', 16, 16)
      const result = handleListContinuation(context)
      expect(result).not.toBeNull()
      expect(result!.newText).toBe('> first\n> second\n> ')
    })
  })

  describe('edge cases', () => {
    it('returns null for regular text', () => {
      const context = createContext('regular text', 12, 12)
      const result = handleListContinuation(context)
      expect(result).toBeNull()
    })

    it('returns null when cursor is at start of line (no line content before cursor)', () => {
      // The function looks at text from lineStart to cursor (start).
      // When cursor is at position 0, lineContent is empty, so no pattern matches.
      const context = createContext('- item', 0, 6)
      const result = handleListContinuation(context)
      expect(result).toBeNull()
    })

    it('returns null for empty text', () => {
      const context = createContext('', 0, 0)
      const result = handleListContinuation(context)
      expect(result).toBeNull()
    })
  })
})
