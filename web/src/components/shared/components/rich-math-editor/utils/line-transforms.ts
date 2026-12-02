/**
 * Text transforms of the rich math editor that work on whole lines: prefixes such as headings, quotes
 * and lists, blocks such as display math and spoilers on lines of their own, and carrying a list on
 * past Enter.
 */

import { lineEndAt, lineStartAt } from '@/components/shared/utils/string-utils'

import { type EditContext, type EditResult, type TransformLabels } from './transform-types'

/**
 * A run of whole lines in the editor's text.
 */
type LineRange = {
  /** Where the first line starts */
  start: number
  /** Where the last line ends, at its newline or at the end of the text */
  end: number
}

/**
 * Finds the whole lines a caret or selection covers. A selection ending right after a newline stops
 * on the line above it, since the line it ends on holds none of it.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The lines the caret or selection covers.
 */
function coveredLines(context: EditContext): LineRange {
  // The caret, the selection and the text
  const { start, end, fullText } = context

  // Where the selection ends, stepped back off a newline it ends with
  const lastCovered = end > start && fullText[end - 1] === '\n' ? end - 1 : end

  // From the first line's start to the last line's end
  return { start: lineStartAt(fullText, start), end: lineEndAt(fullText, lastCovered) }
}

/**
 * Puts a prefix, such as a quote or list marker, at the start of every line the caret or selection
 * covers.
 *
 * @param context - The editor's text and selection.
 * @param prefix - The text each line starts with.
 *
 * @returns The text with the lines prefixed, and the caret after the last of them.
 */
export function insertLinePrefix(context: EditContext, prefix: string): EditResult {
  // The text being edited
  const { fullText } = context

  // The lines the edit acts on
  const lines = coveredLines(context)

  // Those lines, each with the prefix in front
  const prefixedLines = fullText
    .substring(lines.start, lines.end)
    .split('\n')
    .map((line) => prefix + line)
    .join('\n')

  // The text with the prefixed lines in place, and the caret at their end
  return {
    newText: fullText.substring(0, lines.start) + prefixedLines + fullText.substring(lines.end),
    cursorPosition: lines.start + prefixedLines.length,
  }
}

/**
 * Turns the lines the caret or selection covers into H3 headings. A single blank line gets the
 * heading placeholder, selected so typing replaces it.
 *
 * @param context - The editor's text and selection.
 * @param labels - The localized text the editor inserts.
 *
 * @returns The text with the headings, and the caret or selection to show.
 */
export function insertHeading(context: EditContext, labels: TransformLabels): EditResult {
  // The text being edited
  const { fullText } = context

  // The marker that makes a line an H3 heading
  const prefix = '### '

  // The lines the edit acts on
  const lines = coveredLines(context)

  // What those lines hold
  const content = fullText.substring(lines.start, lines.end)

  // A single blank line gets the marker and a placeholder to type over
  if (!content.includes('\n') && content.trim().length === 0) {
    // The text with the placeholder heading in place of the blank line
    const newText =
      fullText.substring(0, lines.start) +
      prefix +
      labels.headingPlaceholder +
      fullText.substring(lines.end)

    // Where the placeholder starts
    const placeholderStart = lines.start + prefix.length

    // The text, with the placeholder selected
    return {
      newText,
      cursorPosition: placeholderStart,
      selectionEnd: placeholderStart + labels.headingPlaceholder.length,
    }
  }

  // Any other lines each take the marker
  return insertLinePrefix(context, prefix)
}

/**
 * A block whose content sits between two fence lines, such as display math or a spoiler.
 */
type FencedBlock = {
  /** The line opening the block */
  openingFence: string
  /** The line closing the block */
  closingFence: string
  /** The content when nothing is selected */
  placeholder: string
}

/**
 * Puts the selection between two fences, each on a line of its own. With nothing selected, a
 * placeholder goes between them, selected so typing replaces it.
 *
 * @param context - The editor's text and selection.
 * @param block - The block's fences and placeholder.
 *
 * @returns The text with the block, and the caret or selection to show.
 */
function insertFencedBlock(context: EditContext, block: FencedBlock): EditResult {
  // The caret, the selection and the text
  const { start, end, selectedText, fullText } = context

  // A newline to end the caret's line first, when text precedes the caret on it
  const lineBreakBefore = start === lineStartAt(fullText, start) ? '' : '\n'

  // The opening fence, on a line of its own
  const opening = `${lineBreakBefore}${block.openingFence}\n`

  // The selection without the newline a selection of whole lines ends with
  const selection = selectedText.replace(/\n$/, '')

  // What goes between the fences
  const content = selection || block.placeholder

  // The closing fence, on a line of its own, with a newline before any text that follows
  const closing = end === fullText.length ? `\n${block.closingFence}` : `\n${block.closingFence}\n`

  // Where the content starts once the opening fence is in
  const contentStart = start + opening.length

  // The text with the block in place of the selection, the caret at the content, and the
  // placeholder selected when nothing was
  return {
    newText: fullText.substring(0, start) + opening + content + closing + fullText.substring(end),
    cursorPosition: contentStart,
    selectionEnd: selection ? undefined : contentStart + content.length,
  }
}

/**
 * Puts display math on lines of its own, holding the selection or a placeholder formula.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the block, and the caret or selection to show.
 */
export const insertBlockMath = (context: EditContext) =>
  insertFencedBlock(context, { openingFence: '$$', closingFence: '$$', placeholder: 'x^2' })

/**
 * Puts a fenced code block on lines of its own, holding the selection or a placeholder.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the block, and the caret or selection to show.
 */
export const insertBlockCode = (context: EditContext) =>
  insertFencedBlock(context, { openingFence: '```', closingFence: '```', placeholder: 'code' })

/**
 * Puts a spoiler block on lines of its own, hiding the selection or a placeholder until the reader
 * opens it.
 *
 * @param context - The editor's text and selection.
 * @param labels - The localized text the editor inserts.
 *
 * @returns The text with the block, and the caret or selection to show.
 */
export const insertSpoiler = (context: EditContext, labels: TransformLabels) =>
  insertFencedBlock(context, {
    openingFence: `:::spoiler[${labels.spoilerLabel}]`,
    closingFence: ':::',
    placeholder: labels.spoilerPlaceholder,
  })

/**
 * Answers Enter on a list item or a quote line. A line holding only its marker ends the list or quote:
 * the marker goes and the line stays blank. A quote line, a `-` or `*` bullet, or an item numbered
 * like `1.` carries on with the next marker, numbered one higher in a numbered list.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text after Enter, or null when the line is neither a list item nor a quote, so Enter
 * does what it does anywhere else.
 */
export function handleListContinuation(context: EditContext): EditResult | null {
  // The caret, the selection and the text
  const { start, end, fullText } = context

  // Where the caret's line starts
  const lineStart = lineStartAt(fullText, start)

  // The caret's line up to the caret
  const textBefore = fullText.substring(lineStart, start)

  // The selection's last line after the selection
  const textAfter = fullText.substring(end, lineEndAt(fullText, end))

  // A line holding a quote or list marker and nothing else
  const isMarkerOnly =
    /^\s*(?:>|[-*]|\d+[.)])\s*$/.test(textBefore) && textAfter.trim().length === 0

  // A marker on its own ends the list, leaving its line blank
  if (isMarkerOnly) {
    // The text up to the marker's line, then the blank line
    const kept = fullText.substring(0, lineStart) + '\n'

    // The text with the marker gone, and the caret on the line after the blank one
    return { newText: kept + fullText.substring(end), cursorPosition: kept.length }
  }

  // An ordered item's indent and number
  const orderedMatch = textBefore.match(/^(\s*)(\d+)\.\s+/)

  // A quote line's or bullet item's marker, its indent included
  const unorderedMatch = textBefore.match(/^\s*[>*-]\s+/)

  // The next item's marker: one number higher in an ordered list, the same marker otherwise
  const nextMarker = orderedMatch
    ? `${orderedMatch[1]}${parseInt(orderedMatch[2], 10) + 1}. `
    : unorderedMatch?.[0]

  // A line that is neither a list item nor a quote has nothing to carry on
  if (nextMarker === undefined) return null

  // The line break and the next item's marker
  const insertion = `\n${nextMarker}`

  // The text with the next item started, and the caret after its marker
  return {
    newText: fullText.substring(0, start) + insertion + fullText.substring(end),
    cursorPosition: start + insertion.length,
  }
}

/**
 * Turns the lines the caret or selection covers into a quote.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the lines quoted, and the caret after the last of them.
 */
export const applyQuote = (context: EditContext) => insertLinePrefix(context, '> ')

/**
 * Turns the lines the caret or selection covers into bullet list items.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the items, and the caret after the last of them.
 */
export const applyBulletList = (context: EditContext) => insertLinePrefix(context, '- ')

/**
 * Turns the lines the caret or selection covers into numbered list items, each numbered 1 for
 * Markdown to count.
 *
 * @param context - The editor's text and selection.
 *
 * @returns The text with the items, and the caret after the last of them.
 */
export const applyNumberedList = (context: EditContext) => insertLinePrefix(context, '1. ')
