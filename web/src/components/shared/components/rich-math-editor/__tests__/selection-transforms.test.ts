import { describe, expect, it } from 'vitest'

import {
  createMarkdownLink,
  insertLatexCommand,
  insertLink,
  wrapSelection,
} from '../utils/selection-transforms'
import { createContext } from './support/edit-context'

describe('wrapSelection', () => {
  it('inserts a selected placeholder when nothing is selected', () => {
    // A caret between two words
    const context = createContext('hello world', 5)

    // Make it bold
    const result = wrapSelection(context, '**', 'text')

    // The placeholder sits between the markers, selected
    expect(result).toEqual({ newText: 'hello**text** world', cursorPosition: 7, selectionEnd: 11 })
  })

  it('selects the whole placeholder whatever its length', () => {
    // An empty editor
    const context = createContext('', 0)

    // Make an inline formula
    const result = wrapSelection(context, '$', 'x^2')

    // The selection covers the three-character placeholder
    expect(result).toEqual({ newText: '$x^2$', cursorPosition: 1, selectionEnd: 4 })
  })

  it('wraps the selection with the caret inside the closing marker', () => {
    // A word selected
    const context = createContext('hello world', 0, 5)

    // Make it bold
    const result = wrapSelection(context, '**', 'text')

    // The word is bold, with the caret after it
    expect(result).toEqual({ newText: '**hello** world', cursorPosition: 7 })
  })

  it('keeps whitespace at the edges of the selection outside the markers', () => {
    // A word selected with the space after it, as a double-click selects it on Windows
    const context = createContext('hello world', 0, 6)

    // Make it bold
    const result = wrapSelection(context, '**', 'text')

    // The markers hug the word, so Markdown still reads them as bold
    expect(result).toEqual({ newText: '**hello** world', cursorPosition: 7 })
  })
})

describe('insertLink', () => {
  it('inserts a selected placeholder link text when nothing is selected', () => {
    // A caret at the end of a word
    const context = createContext('text', 4)

    // Insert a link
    const result = insertLink(context)

    // The placeholder link text is selected, the address empty
    expect(result).toEqual({ newText: 'text[text]()', cursorPosition: 5, selectionEnd: 9 })
  })

  it('makes the selection the link text, with the caret where the address goes', () => {
    // Two words selected
    const context = createContext('click here', 0, 10)

    // Turn them into a link
    const result = insertLink(context)

    // The caret waits inside the parentheses
    expect(result).toEqual({ newText: '[click here]()', cursorPosition: 13 })
  })
})

describe('createMarkdownLink', () => {
  it('links the selection to the trimmed address, with the caret after the link', () => {
    // A word selected
    const context = createContext('text', 0, 4)

    // Paste an address with whitespace around it
    const result = createMarkdownLink(context, '  https://example.com  ')

    // The word links to the address, and the caret follows the link
    expect(result).toEqual({ newText: '[text](https://example.com)', cursorPosition: 27 })
  })
})

describe('insertLatexCommand', () => {
  describe('commands with one argument (e.g. \\hat, \\vec)', () => {
    it('puts the caret in the empty brace of a new formula', () => {
      // An empty editor
      const context = createContext('', 0)

      // Insert a hat
      const result = insertLatexCommand(context, 'hat', 1)

      // The command gets a formula of its own, with the caret in its brace
      expect(result).toEqual({ newText: '$\\hat{}$', cursorPosition: 6 })
    })

    it('makes the selection the argument, with the caret after it inside the formula', () => {
      // A letter selected
      const context = createContext('x', 0, 1)

      // Put a hat on it
      const result = insertLatexCommand(context, 'hat', 1)

      // The letter is the argument, and the caret stays in the formula
      expect(result).toEqual({ newText: '$\\hat{x}$', cursorPosition: 8 })
    })

    it('goes in bare inside a formula', () => {
      // A caret inside an open formula
      const context = createContext('$a + ', 5)

      // Insert a vector
      const result = insertLatexCommand(context, 'vec', 1)

      // No new dollars, and the caret in the brace
      expect(result).toEqual({ newText: '$a + \\vec{}', cursorPosition: 10 })
    })

    it('makes the selection the argument inside a formula', () => {
      // A letter selected inside an open formula
      const context = createContext('$a + x', 5, 6)

      // Put a vector arrow on it
      const result = insertLatexCommand(context, 'vec', 1)

      // The letter is the argument, with the caret after it
      expect(result).toEqual({ newText: '$a + \\vec{x}', cursorPosition: 12 })
    })

    it('puts the caret in the brace of a longer command', () => {
      // An empty editor
      const context = createContext('', 0)

      // Insert an overline
      const result = insertLatexCommand(context, 'overline', 1)

      // The caret lands past the whole command name
      expect(result).toEqual({ newText: '$\\overline{}$', cursorPosition: 11 })
    })

    it('makes a longer selection the argument', () => {
      // An expression selected
      const context = createContext('alpha + beta', 0, 12)

      // Put a hat on it
      const result = insertLatexCommand(context, 'hat', 1)

      // The caret lands past the whole argument
      expect(result).toEqual({ newText: '$\\hat{alpha + beta}$', cursorPosition: 19 })
    })

    it('takes the content of a selected formula as the argument', () => {
      // A whole formula selected, dollars included
      const context = createContext('Let $x$ be', 4, 7)

      // Put a hat on it
      const result = insertLatexCommand(context, 'hat', 1)

      // The formula's content is the argument, inside one pair of dollars
      expect(result).toEqual({ newText: 'Let $\\hat{x}$ be', cursorPosition: 12 })
    })
  })

  describe('symbols (argCount=0)', () => {
    it('puts the caret after the formula of a new symbol', () => {
      // An empty editor
      const context = createContext('', 0)

      // Insert alpha
      const result = insertLatexCommand(context, 'alpha', 0)

      // The symbol gets a formula of its own, with the caret past it
      expect(result).toEqual({ newText: '$\\alpha$', cursorPosition: 8 })
    })

    it('goes in bare inside a formula', () => {
      // A caret inside an open formula
      const context = createContext('$x + ', 5)

      // Insert pi
      const result = insertLatexCommand(context, 'pi', 0)

      // No new dollars, and the caret after the symbol
      expect(result).toEqual({ newText: '$x + \\pi', cursorPosition: 8 })
    })

    it('replaces the selection', () => {
      // A word selected
      const context = createContext('xyz', 0, 3)

      // Insert alpha
      const result = insertLatexCommand(context, 'alpha', 0)

      // The symbol takes the word's place
      expect(result).toEqual({ newText: '$\\alpha$', cursorPosition: 8 })
    })

    it('keeps a space between a symbol and a letter after it inside a formula', () => {
      // A caret before a letter inside a formula
      const context = createContext('$x$', 1)

      // Insert alpha
      const result = insertLatexCommand(context, 'alpha', 0)

      // A space keeps the symbol and the letter apart, with the caret after it
      expect(result).toEqual({ newText: '$\\alpha x$', cursorPosition: 8 })
    })

    it('keeps a new formula a space apart from a formula right before it', () => {
      // A caret right after a symbol's formula
      const context = createContext('$\\alpha$', 8)

      // Insert beta
      const result = insertLatexCommand(context, 'beta', 0)

      // The two formulas stay apart, with the caret past the new one
      expect(result).toEqual({ newText: '$\\alpha$ $\\beta$', cursorPosition: 16 })
    })

    it('keeps a new formula a space apart from a formula right after it', () => {
      // A caret right before a formula
      const context = createContext('$x$', 0)

      // Insert alpha
      const result = insertLatexCommand(context, 'alpha', 0)

      // The two formulas stay apart, with the caret past the new one
      expect(result).toEqual({ newText: '$\\alpha$ $x$', cursorPosition: 8 })
    })
  })

  describe('commands with two arguments (e.g. \\frac)', () => {
    it('puts the caret in the first empty brace of a new formula', () => {
      // An empty editor
      const context = createContext('', 0)

      // Insert a fraction
      const result = insertLatexCommand(context, 'frac', 2)

      // The caret waits for the numerator
      expect(result).toEqual({ newText: '$\\frac{}{}$', cursorPosition: 7 })
    })

    it('makes the selection the first argument, with the caret in the second brace', () => {
      // A number selected
      const context = createContext('5', 0, 1)

      // Turn it into a fraction
      const result = insertLatexCommand(context, 'frac', 2)

      // The number is the numerator, and the caret waits for the denominator
      expect(result).toEqual({ newText: '$\\frac{5}{}$', cursorPosition: 10 })
    })

    it('goes in bare inside a formula', () => {
      // A caret inside an open formula
      const context = createContext('$a + ', 5)

      // Insert a fraction
      const result = insertLatexCommand(context, 'frac', 2)

      // No new dollars, and the caret waits for the numerator
      expect(result).toEqual({ newText: '$a + \\frac{}{}', cursorPosition: 11 })
    })

    it('makes the selection the first argument inside a formula', () => {
      // A letter selected inside an open formula
      const context = createContext('$a + x', 5, 6)

      // Turn it into a fraction
      const result = insertLatexCommand(context, 'frac', 2)

      // The letter is the numerator, and the caret waits for the denominator
      expect(result).toEqual({ newText: '$a + \\frac{x}{}', cursorPosition: 14 })
    })

    it('makes a longer selection the first argument', () => {
      // A word selected
      const context = createContext('numerator', 0, 9)

      // Turn it into a fraction
      const result = insertLatexCommand(context, 'frac', 2)

      // The caret lands past the whole numerator, in the second brace
      expect(result).toEqual({ newText: '$\\frac{numerator}{}$', cursorPosition: 18 })
    })
  })

  describe('placement in text', () => {
    it('puts a new formula between the words around the caret', () => {
      // A caret between two spaces
      const context = createContext('before  after', 7)

      // Insert a vector
      const result = insertLatexCommand(context, 'vec', 1)

      // The formula sits between the words, with the caret in its brace
      expect(result).toEqual({ newText: 'before $\\vec{}$ after', cursorPosition: 13 })
    })

    it('replaces a selection between words', () => {
      // A letter selected between two words
      const context = createContext('before x after', 7, 8)

      // Put a vector arrow on it
      const result = insertLatexCommand(context, 'vec', 1)

      // The formula takes the letter's place, and the rest of the text follows
      expect(result).toEqual({ newText: 'before $\\vec{x}$ after', cursorPosition: 15 })
    })

    it('goes in bare inside display math', () => {
      // A caret inside an open display formula
      const context = createContext('$$\na + ', 7)

      // Insert a hat
      const result = insertLatexCommand(context, 'hat', 1)

      // No new dollars, and the caret in the brace
      expect(result).toEqual({ newText: '$$\na + \\hat{}', cursorPosition: 12 })
    })
  })
})
