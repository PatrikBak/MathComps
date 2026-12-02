/**
 * Text transforms of the rich math editor that rewrite the selection in place, such as making it bold
 * or turning it into a link.
 */

import { assertNever } from '@/components/shared/utils/assert-never'

import { isInMathMode } from './math-delimiters'
import { type EditContext, type EditResult } from './transform-types'

/**
 * Puts a marker on both sides of the selection, such as `**` for bold. Whitespace at the selection's
 * edges stays outside the markers, since Markdown ignores a marker with a space on its inner side.
 * With nothing selected, a placeholder goes between the markers, selected so typing replaces it.
 *
 * @param context - The editor's text and selection.
 * @param marker - The text put on both sides.
 * @param placeholder - The content when nothing is selected.
 *
 * @returns The text with the selection wrapped, and the caret or selection to show.
 */
export function wrapSelection(
  context: EditContext,
  marker: string,
  placeholder: string
): EditResult {
  // The caret, the selection and the text
  const { start, end, selectedText, fullText } = context

  // The selection without the whitespace around it
  const selection = selectedText.trim()

  // The whitespace before the selection's text
  const leading = selectedText.slice(0, selectedText.length - selectedText.trimStart().length)

  // The whitespace after the selection's text
  const trailing = selectedText.slice(leading.length + selection.length)

  // What goes between the markers
  const content = selection || placeholder

  // Where the content starts once the opening marker is in
  const contentStart = start + leading.length + marker.length

  // The text with the content wrapped in place of the selection
  const newText =
    fullText.substring(0, start) +
    leading +
    marker +
    content +
    marker +
    trailing +
    fullText.substring(end)

  // With a selection the caret goes after it, inside the closing marker, and without one the
  // placeholder is selected
  return selection
    ? { newText, cursorPosition: contentStart + selection.length }
    : { newText, cursorPosition: contentStart, selectionEnd: contentStart + placeholder.length }
}

/**
 * A LaTeX command split where the caret goes once it is inserted.
 */
type CommandAtCaret = {
  /** The command up to the caret */
  head: string
  /** The command after the caret */
  tail: string
  /** Whether the command is a symbol taking no argument, such as `\alpha` */
  isSymbol: boolean
}

/**
 * Writes a LaTeX command and splits it where the caret goes: after a symbol or a filled argument, or
 * in the first empty brace.
 *
 * @param command - The command's name, without its backslash.
 * @param argCount - How many arguments the command takes.
 * @param argument - The first argument, empty when there is none yet.
 *
 * @returns The command split at the caret.
 */
function splitAtCaret(command: string, argCount: 0 | 1 | 2, argument: string): CommandAtCaret {
  // The command's name with its backslash
  const name = `\\${command}`

  // Where the caret goes depends on how many arguments the command takes
  switch (argCount) {
    // A symbol, with the caret after it
    case 0:
      return { head: name, tail: '', isSymbol: true }

    // One argument: the caret after it once filled, in its brace while empty
    case 1:
      return argument
        ? { head: `${name}{${argument}}`, tail: '', isSymbol: false }
        : { head: `${name}{`, tail: '}', isSymbol: false }

    // Two arguments: the caret in the second brace once the first is filled, in the first while empty
    case 2:
      return argument
        ? { head: `${name}{${argument}}{`, tail: '}', isSymbol: false }
        : { head: `${name}{`, tail: '}{}', isSymbol: false }

    default:
      return assertNever(argCount)
  }
}

/**
 * Inserts a LaTeX command in place of the selection, which becomes its first argument when it takes
 * one. Outside a formula the command gets a formula of its own. The caret goes after a symbol, past
 * its formula when it has one of its own, after a filled argument, or in the first empty brace.
 *
 * @param context - The editor's text and selection.
 * @param command - The command's name without its backslash, such as `alpha` or `frac`.
 * @param argCount - How many arguments the command takes.
 *
 * @returns The text with the command, and the caret.
 */
export function insertLatexCommand(
  context: EditContext,
  command: string,
  argCount: 0 | 1 | 2
): EditResult {
  // The caret, the selection and the text
  const { start, end, selectedText, fullText } = context

  // A selected formula gives up its dollars, so its content becomes the argument
  const argument = /^\$([^$]+)\$$/.exec(selectedText)?.[1] ?? selectedText

  // The command, split at the caret
  const { head, tail, isSymbol } = splitAtCaret(command, argCount, argument)

  // The text before the selection
  const textBefore = fullText.substring(0, start)

  // The text after the selection
  const textAfter = fullText.substring(end)

  // Inside a formula the command goes in bare
  if (isInMathMode(textBefore)) {
    // A space keeps a symbol from running into a letter after it, as `\alphax` reads as one command
    const separator = isSymbol && /^[a-zA-Z]/.test(textAfter) ? ' ' : ''

    // The text with the command in, and the caret at its split
    return {
      newText: textBefore + head + separator + tail + textAfter,
      cursorPosition: start + head.length + separator.length,
    }
  }

  // Outside a formula the command gets one of its own, opened a space apart from a formula right
  // before it, as two touching formulas read as one broken `$$`
  const opening = textBefore.endsWith('$') ? ' $' : '$'

  // The new formula's end, a space apart from a formula right after it
  const closing = textAfter.startsWith('$') ? '$ ' : '$'

  // Where the caret splits the command inside the new formula
  const caretInFormula = start + opening.length + head.length

  // The text with the new formula in, and the caret at the command's split, or past the closing
  // dollar after a symbol
  return {
    newText: textBefore + opening + head + tail + closing + textAfter,
    cursorPosition: isSymbol ? caretInFormula + tail.length + '$'.length : caretInFormula,
  }
}

/**
 * Turns the selection into a link's text, with the caret where the address goes. With nothing
 * selected, a placeholder link text goes in, selected so typing replaces it.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the link, and the caret or selection to show.
 */
export function insertLink(context: EditContext): EditResult {
  // The caret, the selection and the text
  const { start, end, selectedText, fullText } = context

  // The link's text: the selection, or a placeholder
  const linkText = selectedText || 'text'

  // The link up to where its address goes
  const head = `[${linkText}](`

  // The text with the link, its address empty, in place of the selection
  const newText = fullText.substring(0, start) + head + ')' + fullText.substring(end)

  // Where the link's text starts
  const linkTextStart = start + '['.length

  // With a selection the caret waits for the address, and without one the placeholder is selected
  return selectedText
    ? { newText, cursorPosition: start + head.length }
    : { newText, cursorPosition: linkTextStart, selectionEnd: linkTextStart + linkText.length }
}

/**
 * Turns the selection into a link to an address.
 *
 * @param context - The editor's text and selection.
 * @param url - The address, possibly with whitespace around it.
 *
 * @returns The text with the link, and the caret after it.
 */
export function createMarkdownLink(context: EditContext, url: string): EditResult {
  // The caret, the selection and the text
  const { start, end, selectedText, fullText } = context

  // The link, its address trimmed
  const link = `[${selectedText}](${url.trim()})`

  // The text with the link in place of the selection, and the caret after it
  return {
    newText: fullText.substring(0, start) + link + fullText.substring(end),
    cursorPosition: start + link.length,
  }
}

/**
 * Makes the selection bold, or inserts a placeholder in bold.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the bold text, and the caret or selection to show.
 */
export const applyBold = (context: EditContext) => wrapSelection(context, '**', 'text')

/**
 * Makes the selection italic, or inserts a placeholder in italics.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the italic text, and the caret or selection to show.
 */
export const applyItalic = (context: EditContext) => wrapSelection(context, '*', 'text')

/**
 * Makes the selection inline code, or inserts a placeholder as inline code.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the code, and the caret or selection to show.
 */
export const applyInlineCode = (context: EditContext) => wrapSelection(context, '`', 'code')

/**
 * Makes the selection an inline formula, or inserts a placeholder formula.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the formula, and the caret or selection to show.
 */
export const applyInlineMath = (context: EditContext) => wrapSelection(context, '$', 'x^2')
