/**
 * Text transforms of the rich math editor that work on whole lines: prefixes such as headings, quotes
 * and lists, block math and code on lines of their own, and carrying a list on past Enter.
 */

import { type EditContext, type EditResult, type TransformLabels } from './transform-types'

/**
 * Inserts a line prefix (for quotes and lists). Handles multi-line selections
 * by prefixing each line.
 *
 * @param context - The current editor context.
 * @param prefix - The prefix to insert.
 *
 * @returns The new text and cursor position.
 */
export function insertLinePrefix(context: EditContext, prefix: string): EditResult {
  // Get context data
  const { start, end, fullText } = context

  // When end is at the start of a line, we will exclude that line
  const effectiveEnd = end > start && fullText[end - 1] === '\n' ? end - 1 : end

  // Find start of the first line
  const startLineStart = fullText.lastIndexOf('\n', start - 1) + 1

  // Find end of the last line (index of next newline or end of string)
  const nextNewline = fullText.indexOf('\n', effectiveEnd)
  const endLineEnd = nextNewline === -1 ? fullText.length : nextNewline

  // Extract the text for the affected lines
  const linesText = fullText.substring(startLineStart, endLineEnd)

  // Prefix each line
  const prefixedText = linesText
    .split('\n')
    .map((line) => prefix + line)
    .join('\n')

  // Return new text with prefixed lines and cursor at the end of the affected range
  return {
    newText: fullText.substring(0, startLineStart) + prefixedText + fullText.substring(endLineEnd),
    cursorPosition: startLineStart + prefixedText.length,
  }
}

/**
 * Inserts an H3 heading at the current line.
 * If the line is empty, inserts '### [placeholder]' with the placeholder selected.
 * If the line has content (or multiple lines selected), prefixes each line with '### '.
 *
 * @param context - The current editor context.
 * @param labels - The localized labels for inserted text.
 *
 * @returns The new text and cursor position.
 */
export function insertHeading(context: EditContext, labels: TransformLabels): EditResult {
  // Get context data
  const { start, end, fullText } = context

  // Calculate the effective range of lines involved
  // When end is at the start of a line (and not same as start), we exclude that line
  const effectiveEnd = end > start && fullText[end - 1] === '\n' ? end - 1 : end

  // Find start of the first line
  const startLineStart = fullText.lastIndexOf('\n', start - 1) + 1

  // Find end of the last line
  const nextNewline = fullText.indexOf('\n', effectiveEnd)
  const endLineEnd = nextNewline === -1 ? fullText.length : nextNewline

  // Get the content of the affected lines
  const content = fullText.substring(startLineStart, endLineEnd)

  // Check if we are acting on a single empty line (or whitespace only)
  if (!content.includes('\n') && content.trim().length === 0) {
    // Determine prefix and placeholder
    const prefix = '### '
    const placeholder = labels.headingPlaceholder

    // Replace the empty line with prefix + placeholder
    const newText =
      fullText.substring(0, startLineStart) + prefix + placeholder + fullText.substring(endLineEnd)
    const cursorPosition = startLineStart + prefix.length

    // Return the new text with placeholder selected for immediate replacement
    return {
      newText,
      cursorPosition,
      selectionEnd: cursorPosition + placeholder.length,
    }
  }

  // Otherwise, use generic line prefixing (handles single non-empty line and multi-line)
  return insertLinePrefix(context, '### ')
}

/**
 * Inserts block/display math with proper newlines.
 * If nothing is selected, inserts a placeholder that can be immediately replaced.
 *
 * @param context - The current editor context.
 *
 * @returns The new text and cursor position.
 */
export function insertBlockMath(context: EditContext): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // Get the index of where the line starts
  const lineStart = fullText.lastIndexOf('\n', start - 1) + 1

  // Check if the cursor is at the start/end of the line
  const isAtLineStart = start === lineStart
  const isAtEnd = end === fullText.length

  // Build opening delimiter (with leading newline if needed)
  let before = ''
  if (!isAtLineStart && start > 0) before += '\n'
  before += '$$\n'

  // Build closing delimiter (with trailing newline if not at end)
  let after = '\n$$'
  if (!isAtEnd) after += '\n'

  // Build the text
  const content = selectedText || 'x^2'
  const newText = fullText.substring(0, start) + before + content + after + fullText.substring(end)

  // If something was selected before, we'll not select anything
  // We'll just put the cursor at the start of the inserted content
  if (selectedText) {
    return {
      newText,
      cursorPosition: start + before.length,
    }
  }

  // If nothing was selected before, we'll select the inserted content (the placeholder)
  return {
    newText,
    cursorPosition: start + before.length,
    selectionEnd: start + before.length + content.length,
  }
}

/**
 * Inserts a fenced code block (```code```).
 * Always inserts block syntax, never inline.
 * If nothing is selected, inserts a placeholder that can be immediately replaced.
 *
 * @param context - The current editor context.
 *
 * @returns The new text and cursor position.
 */
export function insertBlockCode(context: EditContext): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // Get the index of where the line starts
  const lineStart = fullText.lastIndexOf('\n', start - 1) + 1

  // Check if the cursor is at the start/end of the line
  const isAtLineStart = start === lineStart
  const isAtEnd = end === fullText.length

  // Build the opening delimiter (with leading newline if needed)
  let before = ''
  if (!isAtLineStart && start > 0) before += '\n'
  before += '```\n'

  // Build the closing delimiter (with trailing newline if not at end)
  let after = '\n```'
  if (!isAtEnd) after += '\n'

  // Use placeholder when nothing is selected
  const content = selectedText || 'code'

  // Build the new text
  const newText = fullText.substring(0, start) + before + content + after + fullText.substring(end)

  // Calculate the cursor position
  const cursorPosition = start + before.length

  // Return the new text, cursor position,
  // and the selection used only if nothing was originally selected
  return {
    newText,
    cursorPosition: cursorPosition,
    selectionEnd: selectedText ? undefined : cursorPosition + content.length,
  }
}

/**
 * Handles the Enter key for list and blockquote continuation.
 *
 * - If on a list/quote item with content -> continues (next bullet, incremented number, or quote).
 * - If on an empty list/quote item -> removes the marker (exits mode).
 * - Otherwise -> returns null (let default behavior happen).
 *
 * @param context - The current editor context.
 *
 * @returns The new text and cursor position, or null if no action was taken.
 */
export function handleListContinuation(context: EditContext): EditResult | null {
  // Get context data
  const { start, end, fullText } = context

  // Find start of current line
  const lineStart = fullText.lastIndexOf('\n', start - 1) + 1
  const lineContent = fullText.substring(lineStart, start)

  // Check for an empty blockquote line / unordered list / ordered list line
  const blockquoteMatch = lineContent.match(/^(\s*)(>)\s*$/)
  const unorderedListMatch = lineContent.match(/^(\s*)([-*])\s*$/)
  const orderedListMatch = lineContent.match(/^(\s*)(\d+\.|\d+\))\s*$/)

  // If we hit 'Enter' on a line with just a list marker, we'll remove the marker and
  // insert a new line (effectively "exiting" the list/quote mode)
  if (blockquoteMatch || unorderedListMatch || orderedListMatch) {
    return {
      newText: fullText.substring(0, lineStart) + '\n' + fullText.substring(start),
      cursorPosition: lineStart + 1,
    }
  }

  // Check for a non-empty list item or blockquote
  const blockquotePrefixMatch = lineContent.match(/^(\s*)(>)\s+/)
  const unorderedPrefixMatch = lineContent.match(/^(\s*)([-*])\s+/)
  const orderedPrefixMatch = lineContent.match(/^(\s*)(\d+)\.\s+/)

  // We will handle all matches at once
  const match = blockquotePrefixMatch || unorderedPrefixMatch || orderedPrefixMatch

  // No match means no edit
  if (!match) return null

  // If we have a match, we will continue the list
  let prefix = match[0]

  // If we have an ordered list, we will increment the number
  if (orderedPrefixMatch) {
    // Parse out the indent and number
    const indent = orderedPrefixMatch[1]
    const number = parseInt(orderedPrefixMatch[2], 10)

    // Reset the prefix to include the higher number
    prefix = `${indent}${number + 1}. `
  }

  // Return the new text and cursor position one index after the new item
  return {
    newText: fullText.substring(0, start) + '\n' + prefix + fullText.substring(end),
    cursorPosition: start + 1 + prefix.length,
  }
}

/** Applies blockquote (> ) formatting to the current line or selection. */
export const applyQuote = (context: EditContext) => insertLinePrefix(context, '> ')

/** Applies bullet list (- ) formatting to the current line or selection. */
export const applyBulletList = (context: EditContext) => insertLinePrefix(context, '- ')

/** Applies numbered list (1. ) formatting to the current line or selection. */
export const applyNumberedList = (context: EditContext) => insertLinePrefix(context, '1. ')
