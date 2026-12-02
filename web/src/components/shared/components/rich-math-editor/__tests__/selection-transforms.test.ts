import { describe, expect, it } from 'vitest'

import {
  createMarkdownLink,
  insertLatexCommand,
  insertLink,
  insertSpoiler,
  isInMathMode,
  wrapSelection,
} from '../utils/selection-transforms'
import { createContext, mockLabels } from './support/edit-context'

describe('isInMathMode', () => {
  describe('inline math ($...$)', () => {
    it('returns false when no math delimiters', () => {
      expect(isInMathMode('hello world')).toBe(false)
      expect(isInMathMode('')).toBe(false)
    })

    it('returns true when inside inline math', () => {
      expect(isInMathMode('text $x + ')).toBe(true)
      expect(isInMathMode('$')).toBe(true)
      expect(isInMathMode('hello $\\alpha')).toBe(true)
    })

    it('returns false when inline math is closed', () => {
      expect(isInMathMode('text $x + y$ more')).toBe(false)
      expect(isInMathMode('$x$')).toBe(false)
      expect(isInMathMode('$a$ and $b$')).toBe(false)
    })

    it('returns true when inside second inline math block', () => {
      expect(isInMathMode('$a$ and $b')).toBe(true)
    })
  })

  describe('display math ($$...$$)', () => {
    it('returns true when inside display math', () => {
      expect(isInMathMode('text $$x + ')).toBe(true)
      expect(isInMathMode('$$')).toBe(true)
      expect(isInMathMode('$$\n\\alpha')).toBe(true)
    })

    it('returns false when display math is closed', () => {
      expect(isInMathMode('text $$x + y$$ more')).toBe(false)
      expect(isInMathMode('$$x$$')).toBe(false)
    })

    it('returns true when inside second display math block', () => {
      expect(isInMathMode('$$a$$ and $$b')).toBe(true)
    })
  })

  describe('escaped dollars (\\$)', () => {
    it('ignores escaped dollar signs - not in math mode', () => {
      expect(isInMathMode('costs \\$5')).toBe(false)
      expect(isInMathMode('\\$100 is the price')).toBe(false)
      expect(isInMathMode('prices: \\$10, \\$20, \\$30')).toBe(false)
    })

    it('correctly handles escaped dollars mixed with real math', () => {
      // "\$5 in math $x$" - escaped dollar, then closed math
      expect(isInMathMode('\\$5 in math $x$')).toBe(false)
      // "\$5 and $x" - escaped dollar, then open math
      expect(isInMathMode('\\$5 and $x')).toBe(true)
    })

    it('handles escaped dollars inside math mode', () => {
      // "$price is \\$5" - inside math, escaped dollar is just text
      expect(isInMathMode('$price is \\$5')).toBe(true)
    })

    it('handles multiple escaped dollars', () => {
      // three escaped, not in math
      expect(isInMathMode('\\$\\$\\$')).toBe(false)
    })
  })

  describe('mixed inline and display', () => {
    it('handles display math followed by text', () => {
      expect(isInMathMode('$$a + b$$\nsome text')).toBe(false)
    })

    it('handles inline after display', () => {
      expect(isInMathMode('$$a$$\n$b')).toBe(true)
    })

    it('handles closed inline after display', () => {
      expect(isInMathMode('$$a$$\n$b$')).toBe(false)
    })

    it('handles inline inside display is still display mode', () => {
      // Inside $$ block, a single $ is just text
      expect(isInMathMode('$$a $ b')).toBe(true)
    })
  })

  describe('edge cases', () => {
    it('handles multiple $$ signs correctly', () => {
      // inside display math
      expect(isInMathMode('$$')).toBe(true)
    })

    it('handles newlines in display math', () => {
      expect(isInMathMode('$$\na = b\nc = d\n')).toBe(true)
    })

    it('handles complex nested scenario', () => {
      // ended with open inline math
      const text = 'Some text $$a + b = c$$ more text $x = '
      expect(isInMathMode(text)).toBe(true)
    })

    it('handles empty string', () => {
      expect(isInMathMode('')).toBe(false)
    })

    it('handles only whitespace', () => {
      expect(isInMathMode('   \n\t  ')).toBe(false)
    })
  })
})

describe('wrapSelection', () => {
  describe('without placeholder', () => {
    it('wraps empty selection with markers (no placeholder)', () => {
      const context = createContext('hello world', 5, 5)
      const result = wrapSelection(context, '**', '**')
      expect(result.newText).toBe('hello**** world')
      expect(result.cursorPosition).toBe(7) // after opening marker
      expect(result.selectionEnd).toBeUndefined() // no selection without placeholder
    })

    it('wraps selected text with markers', () => {
      const context = createContext('hello world', 0, 5)
      const result = wrapSelection(context, '**', '**')
      expect(result.newText).toBe('**hello** world')
      // Cursor is after before + selectedText (before closing marker)
      expect(result.cursorPosition).toBe(7) // 0 + 2(**) + 5(hello)
      expect(result.selectionEnd).toBeUndefined()
    })

    it('works with asymmetric markers', () => {
      const context = createContext('code here', 0, 4)
      const result = wrapSelection(context, '`', '`')
      expect(result.newText).toBe('`code` here')
    })

    it('handles markers at end of text', () => {
      const context = createContext('hello', 5, 5)
      const result = wrapSelection(context, '**', '**')
      expect(result.newText).toBe('hello****')
    })
  })

  describe('with placeholder', () => {
    it('inserts placeholder when nothing selected', () => {
      const context = createContext('hello world', 5, 5)
      const result = wrapSelection(context, '**', '**', 'text')
      expect(result.newText).toBe('hello**text** world')
      expect(result.cursorPosition).toBe(7) // start of placeholder
      expect(result.selectionEnd).toBe(11) // end of placeholder
    })

    it('inserts placeholder for inline math', () => {
      const context = createContext('', 0, 0)
      const result = wrapSelection(context, '$', '$', 'math')
      expect(result.newText).toBe('$math$')
      expect(result.cursorPosition).toBe(1) // after $
      expect(result.selectionEnd).toBe(5) // before closing $
    })

    it('ignores placeholder when text is selected', () => {
      const context = createContext('hello world', 0, 5)
      const result = wrapSelection(context, '**', '**', 'text')
      expect(result.newText).toBe('**hello** world')
      expect(result.cursorPosition).toBe(7)
      expect(result.selectionEnd).toBeUndefined() // no selection when text was already selected
    })

    it('inserts placeholder for inline code', () => {
      const context = createContext('before after', 7, 7)
      const result = wrapSelection(context, '`', '`', 'code')
      expect(result.newText).toBe('before `code`after')
      expect(result.cursorPosition).toBe(8) // after `
      expect(result.selectionEnd).toBe(12) // before closing `
    })
  })
})

describe('insertLink', () => {
  it('inserts link template with placeholder when no selection', () => {
    const context = createContext('text', 4, 4)
    const result = insertLink(context)
    expect(result.newText).toBe('text[text]()')
    expect(result.cursorPosition).toBe(5) // start + 1 (after '[')
    expect(result.selectionEnd).toBe(9) // start + 1 + 4 ('text')
  })

  it('wraps selected text as link text with cursor in parens for URL', () => {
    const context = createContext('click here', 0, 10)
    const result = insertLink(context)
    expect(result.newText).toBe('[click here]()')
    // Cursor should be inside parentheses: [ + 'click here' + ]( = 1 + 10 + 2 = 13
    expect(result.cursorPosition).toBe(13)
    expect(result.selectionEnd).toBeUndefined()
  })
})

describe('createMarkdownLink', () => {
  it('creates link with provided URL', () => {
    const context = createContext('text', 0, 4)
    const result = createMarkdownLink(context, 'https://example.com')
    expect(result.newText).toBe('[text](https://example.com)')
  })

  it('does not normalize www. URLs (just trims)', () => {
    const context = createContext('text', 0, 4)
    const result = createMarkdownLink(context, '  www.example.com  ')
    expect(result.newText).toBe('[text](www.example.com)')
    expect(result.newText).not.toContain('https://')
  })
})

describe('insertSpoiler', () => {
  it('inserts spoiler with placeholder when nothing selected', () => {
    const context = createContext('text', 4, 4)
    const result = insertSpoiler(context, mockLabels)
    expect(result.newText).toBe('text:::spoiler[Hidden text]\nhidden content\n:::')
    // text(4) + ":::spoiler[Hidden text]\n" (length: 11 + 11 + 2 = 24) = 28
    expect(result.cursorPosition).toBe(28)
    // selection covers 'hidden content' (length 14)
    expect(result.selectionEnd).toBe(42)
  })

  it('wraps selected text in spoiler', () => {
    const context = createContext('hidden secret', 0, 13)
    const result = insertSpoiler(context, mockLabels)
    expect(result.newText).toBe(':::spoiler[Hidden text]\nhidden secret\n:::')
    // ":::spoiler[Hidden text]\n" = 24 chars
    expect(result.cursorPosition).toBe(24) // after ":::spoiler[Hidden text]\n"
    expect(result.selectionEnd).toBeUndefined() // no selection when text was already selected
  })
})

describe('insertLatexCommand', () => {
  describe('single argument commands (e.g., \\hat, \\vec)', () => {
    it('inserts \\hat{} with cursor inside braces when not in math mode, nothing selected', () => {
      // Should wrap with $ and place cursor inside braces: $\hat{|}$
      const context = createContext('', 0, 0)
      const result = insertLatexCommand(context, 'hat', 1)
      expect(result.newText).toBe('$\\hat{}$')
      // Cursor: $ (1) + \hat{ (5) = 6
      expect(result.cursorPosition).toBe(6)
    })

    it('inserts \\hat{text} with cursor after when not in math mode, text selected', () => {
      // Selected "x" -> $\hat{x}|$
      const context = createContext('x', 0, 1)
      const result = insertLatexCommand(context, 'hat', 1)
      expect(result.newText).toBe('$\\hat{x}$')
      // Cursor: $ (1) + \hat{ (5) + x (1) + } (1) = 8
      expect(result.cursorPosition).toBe(8)
    })

    it('inserts \\vec{} without $ wrapper when already in math mode', () => {
      // Already in math: $a + |  -> $a + \vec{|}
      const context = createContext('$a + ', 5, 5)
      const result = insertLatexCommand(context, 'vec', 1)
      expect(result.newText).toBe('$a + \\vec{}')
      // Cursor: start (5) + \vec{ (5) = 10
      expect(result.cursorPosition).toBe(10)
    })

    it('inserts \\vec{x} in math mode when text selected', () => {
      // Already in math: $a + x|  -> $a + \vec{x}|
      const context = createContext('$a + x', 5, 6)
      const result = insertLatexCommand(context, 'vec', 1)
      expect(result.newText).toBe('$a + \\vec{x}')
      // Cursor: start (5) + \vec{ (5) + x (1) + } (1) = 12
      expect(result.cursorPosition).toBe(12)
    })
  })

  describe('simple symbols (argCount=0)', () => {
    it('inserts symbol with $ wrapper and cursor after when not in math mode', () => {
      // "alpha" -> "$\alpha|$"
      const context = createContext('', 0, 0)
      const result = insertLatexCommand(context, 'alpha', 0)
      expect(result.newText).toBe('$\\alpha$')
      // Cursor: $ (1) + \alpha (6) + $ (1) = 8
      expect(result.cursorPosition).toBe(8)
    })

    it('inserts symbol without $ wrapper when already in math mode', () => {
      // Already in math: "$x + |" -> "$x + \pi"
      const context = createContext('$x + ', 5, 5)
      const result = insertLatexCommand(context, 'pi', 0)
      expect(result.newText).toBe('$x + \\pi')
      // Cursor: start (5) + \pi (3) = 8
      expect(result.cursorPosition).toBe(8)
    })

    it('replaces selection with simple symbol', () => {
      // Selected "xyz" -> "$\alpha$"
      const context = createContext('xyz', 0, 3)
      const result = insertLatexCommand(context, 'alpha', 0)
      expect(result.newText).toBe('$\\alpha$')
      expect(result.cursorPosition).toBe(8)
    })

    it('handles symbol insertion in display math mode', () => {
      // Inside display math: "$$\n|" -> "$$\n\infty"
      const context = createContext('$$\n', 3, 3)
      const result = insertLatexCommand(context, 'infty', 0)
      expect(result.newText).toBe('$$\n\\infty')
      // Cursor: start (3) + \infty (6) = 9
      expect(result.cursorPosition).toBe(9)
    })
  })

  describe('two argument commands (e.g., \\frac)', () => {
    it('inserts \\frac{}{} with cursor in first braces when not in math mode, nothing selected', () => {
      // Should wrap with $ and place cursor in first braces: $\frac{|}{}$
      const context = createContext('', 0, 0)
      const result = insertLatexCommand(context, 'frac', 2)
      expect(result.newText).toBe('$\\frac{}{}$')
      // Cursor: $ (1) + \frac{ (6) = 7
      expect(result.cursorPosition).toBe(7)
    })

    it('inserts \\frac{text}{} with cursor in second braces when not in math mode, text selected', () => {
      // Selected "5" -> $\frac{5}{|}$
      const context = createContext('5', 0, 1)
      const result = insertLatexCommand(context, 'frac', 2)
      expect(result.newText).toBe('$\\frac{5}{}$')
      // Cursor: $ (1) + \frac{ (6) + 5 (1) + }{ (2) = 10
      expect(result.cursorPosition).toBe(10)
    })

    it('inserts \\frac{}{} without $ wrapper when already in math mode', () => {
      // Already in math: $a + |  -> $a + \frac{|}{}
      const context = createContext('$a + ', 5, 5)
      const result = insertLatexCommand(context, 'frac', 2)
      expect(result.newText).toBe('$a + \\frac{}{}')
      // Cursor: start (5) + \frac{ (6) = 11
      expect(result.cursorPosition).toBe(11)
    })

    it('inserts \\frac{x}{} in math mode when text selected', () => {
      // Already in math: $a + x|  -> $a + \frac{x}{|}
      const context = createContext('$a + x', 5, 6)
      const result = insertLatexCommand(context, 'frac', 2)
      expect(result.newText).toBe('$a + \\frac{x}{}')
      // Cursor: start (5) + \frac{ (6) + x (1) + }{ (2) = 14
      expect(result.cursorPosition).toBe(14)
    })
  })

  describe('edge cases', () => {
    it('defaults to argCount=0 when not specified (simple symbol)', () => {
      const context = createContext('', 0, 0)
      const result = insertLatexCommand(context, 'infty')
      expect(result.newText).toBe('$\\infty$')
      // Cursor at end: $ (1) + \infty (6) + $ (1) = 8
      expect(result.cursorPosition).toBe(8)
    })

    it('handles longer command names correctly (overline)', () => {
      const context = createContext('', 0, 0)
      const result = insertLatexCommand(context, 'overline', 1)
      expect(result.newText).toBe('$\\overline{}$')
      // Cursor: $ (1) + \overline{ (10) = 11
      expect(result.cursorPosition).toBe(11)
    })

    it('handles multi-character selection correctly', () => {
      const context = createContext('alpha + beta', 0, 12)
      const result = insertLatexCommand(context, 'hat', 1)
      expect(result.newText).toBe('$\\hat{alpha + beta}$')
      // Cursor after: $ (1) + \hat{ (5) + 12 chars + } (1) = 19
      expect(result.cursorPosition).toBe(19)
    })

    it('inserts command in middle of existing text', () => {
      const context = createContext('before  after', 7, 7)
      const result = insertLatexCommand(context, 'vec', 1)
      expect(result.newText).toBe('before $\\vec{}$ after')
      // Cursor: 7 (start) + $ (1) + \vec{ (5) = 13
      expect(result.cursorPosition).toBe(13)
    })

    it('inserts command in middle of existing text with selection', () => {
      const context = createContext('before x after', 7, 8)
      const result = insertLatexCommand(context, 'vec', 1)
      expect(result.newText).toBe('before $\\vec{x}$ after')
      // Cursor: 7 (start) + $ (1) + \vec{ (5) + x (1) + } (1) = 15
      expect(result.cursorPosition).toBe(15)
    })

    it('detects display math mode ($$) and does not wrap', () => {
      // Inside display math: $$\na + | -> no additional $ wrapper
      const context = createContext('$$\na + ', 7, 7)
      const result = insertLatexCommand(context, 'hat', 1)
      expect(result.newText).toBe('$$\na + \\hat{}')
      // Cursor: start (7) + \hat{ (5) = 12
      expect(result.cursorPosition).toBe(12)
    })

    it('handles 2-arg command with longer selection', () => {
      const context = createContext('numerator', 0, 9)
      const result = insertLatexCommand(context, 'frac', 2)
      expect(result.newText).toBe('$\\frac{numerator}{}$')
      // Cursor: $ (1) + \frac{ (6) + numerator (9) + }{ (2) = 18
      expect(result.cursorPosition).toBe(18)
    })

    it('correctly positions cursor in 2-arg command in display math mode', () => {
      const context = createContext('$$\n', 3, 3)
      const result = insertLatexCommand(context, 'frac', 2)
      expect(result.newText).toBe('$$\n\\frac{}{}')
      // Cursor: start (3) + \frac{ (6) = 9
      expect(result.cursorPosition).toBe(9)
    })
  })
})
