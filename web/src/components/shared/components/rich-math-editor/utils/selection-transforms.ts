/**
 * Text transforms of the rich math editor that rewrite the selection in place, such as making it bold
 * or turning it into a link.
 */

import { type EditContext, type EditResult, type TransformLabels } from './transform-types'

/**
 * Wraps selected text (or cursor position) with before/after markers.
 * If nothing is selected and a placeholder is provided, inserts the placeholder
 * and returns selection bounds so it can be highlighted for immediate replacement.
 *
 * @param context - The current editor context.
 * @param before - The text to insert before the selection.
 * @param after - The text to insert after the selection (optional).
 * @param placeholder - The placeholder text to insert if nothing is selected (optional).
 *
 * @returns The new text and cursor position.
 */
export function wrapSelection(
  context: EditContext,
  before: string,
  after: string = '',
  placeholder?: string
): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // Build the new text with the wrapped selection
  const newText =
    fullText.substring(0, start) +
    before +
    (selectedText || placeholder || '') +
    after +
    fullText.substring(end)

  // If nothing is selected and placeholder provided...
  if (!selectedText && placeholder) {
    // Place cursor at the start of the placeholder
    const cursorPosition = start + before.length

    // Return new context with selected placeholder
    return {
      newText,
      cursorPosition,
      selectionEnd: cursorPosition + placeholder.length,
    }
  }

  // By default place cursor at the end of the selection
  // (which might be empty so the cursor will be at the start)
  return {
    newText,
    cursorPosition: start + before.length + selectedText.length,
  }
}

/**
 * Inserts a LaTeX command or symbol with zero, one, or two arguments.
 * Auto-wraps with $...$ if not already in math mode.
 *
 * - For 0-arg symbols (e.g., \alpha, \pi): inserts just the symbol
 * - For 1-arg commands (e.g., \hat, \vec): inserts `\hat{text}` or `\hat{}`
 * - For 2-arg commands (e.g., \frac): inserts `\frac{text}{}` or `\frac{}{}`
 *
 * If text is selected, it becomes the first argument (for 1 or 2 arg commands).
 * Cursor is positioned after the insertion (or inside braces for commands with args).
 *
 * @param context - The current editor context.
 * @param command - The LaTeX command name without backslash (e.g., 'alpha', 'hat', 'frac').
 * @param argCount - Number of arguments (0, 1, or 2). Defaults to 0.
 *
 * @returns The new text and cursor position.
 */
export function insertLatexCommand(
  context: EditContext,
  command: string,
  argCount: 0 | 1 | 2 = 0
): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // Get the text before the cursor
  const textBefore = fullText.substring(0, start)

  // Check if we are in math mode
  const inMath = isInMathMode(textBefore)

  // We will build the template based on argument count and selection
  let template: string
  let cursorOffset: number

  // Handle the different argument counts
  switch (argCount) {
    case 0:
      // Simple symbol like \alpha, \pi - no braces
      template = `\\${command}`
      cursorOffset = template.length
      break

    case 1:
      // Single-argument command like \hat{} or \hat{sel}
      template = selectedText ? `\\${command}{${selectedText}}` : `\\${command}{}`

      // Position cursor after selection or inside empty braces
      if (selectedText) {
        // After: \cmd{sel}| -> 1 + cmd.length + 1 + sel.length + 1
        cursorOffset = 1 + command.length + 1 + selectedText.length + 1
      } else {
        // After: \cmd{|} -> inside braces = 1 + cmd.length + 1
        cursorOffset = 1 + command.length + 1
      }
      break

    case 2:
      // Two-argument command like \frac{}{} or \frac{sel}{}
      template = selectedText ? `\\${command}{${selectedText}}{}` : `\\${command}{}{}`

      // Position cursor inside second braces
      // \frac{sel}{}  -> after {sel} and inside second {}
      // \frac{}{}     -> inside first {}
      if (selectedText) {
        // After: \cmd{sel}{|} -> backslash + cmd + { + sel + }{ = 1 + cmd.length + 1 + sel.length + 2
        cursorOffset = 1 + command.length + 1 + selectedText.length + 2
      } else {
        // After: \cmd{|}{} -> inside first braces = 1 + cmd.length + 1
        cursorOffset = 1 + command.length + 1
      }
      break
  }

  // Wrap with $ if not in math mode
  const finalTemplate = inMath ? template : `$${template}$`
  const baseOffset = inMath ? 0 : 1
  // For case 0, cursor should be at the very end (after trailing $ if not in math mode)
  const trailingOffset = argCount === 0 && !inMath ? 1 : 0
  const finalCursorOffset = baseOffset + cursorOffset + trailingOffset

  // Return the new text and cursor position...
  return {
    newText: textBefore + finalTemplate + fullText.substring(end),
    cursorPosition: start + finalCursorOffset,
  }
}

/**
 * Inserts a markdown link.
 *
 * - If text selected: wraps as [selected text](|) with cursor in parens
 * - If no selection: inserts [text](|) with 'text' selected
 *
 * @param context - The current editor context.
 *
 * @returns The new text and cursor position.
 */
export function insertLink(context: EditContext): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // If something is selected
  if (selectedText) {
    // Wrap selection as link text, cursor goes inside parentheses for URL
    const markdown = `[${selectedText}]()`
    return {
      newText: fullText.substring(0, start) + markdown + fullText.substring(end),
      cursorPosition: start + selectedText.length + 3,
    }
  } else {
    // No selection: we'll insert a placeholder and select it
    const placeholder = 'text'
    const markdown = `[${placeholder}]()`

    // Return the new text and cursor position, with selected placeholder
    return {
      newText: fullText.substring(0, start) + markdown + fullText.substring(end),
      cursorPosition: start + 1,
      selectionEnd: start + 1 + placeholder.length,
    }
  }
}

/**
 * Creates a markdown link from selected text and a URL.
 * Used when pasting a URL over selected text.
 *
 * @param context - The current editor context.
 * @param url - The URL to create the link from.
 *
 * @returns The new text and cursor position.
 */
export function createMarkdownLink(context: EditContext, url: string): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // Get the markdown link
  const markdown = `[${selectedText}](${url.trim()})`

  // Return the new text and cursor position after the link
  return {
    newText: fullText.substring(0, start) + markdown + fullText.substring(end),
    cursorPosition: start + markdown.length,
  }
}

/**
 * Inserts a spoiler block with the directive format :::spoiler[Label]\ncontent\n:::
 * If no text is selected, inserts a placeholder that can be immediately replaced.
 *
 * @param context - The current editor context.
 * @param labels - The localized labels for inserted text.
 *
 * @returns The new text and cursor position.
 */
export function insertSpoiler(context: EditContext, labels: TransformLabels): EditResult {
  // Get context data
  const { start, end, selectedText, fullText } = context

  // Build the content
  const content = selectedText || labels.spoilerPlaceholder

  // Build the new text using directive syntax
  const spoilerBlock = `:::spoiler[${labels.spoilerLabel}]\n${content}\n:::`
  const newText = fullText.substring(0, start) + spoilerBlock + fullText.substring(end)

  // Position cursor at start of content, with selection to end of content
  // Length includes: ":::spoiler[" (11) + label + "]\n" (2)
  const contentStart = start + 11 + labels.spoilerLabel.length + 2

  // Return the new text and cursor position, with content selected only if selected originally
  return {
    newText,
    cursorPosition: contentStart,
    selectionEnd: selectedText ? undefined : contentStart + content.length,
  }
}

/**
 * Determines if the cursor position is inside a math context.
 * Supports both inline ($...$) and display ($$...$$) math modes.
 * Correctly ignores escaped dollar signs (\$).
 *
 * @param textBefore - The text content before the cursor position
 *
 * @returns true if cursor is inside math mode, false otherwise
 */
export function isInMathMode(textBefore: string): boolean {
  // First, remove escaped dollar signs (\$) - they don't count as math delimiters
  const withoutEscaped = textBefore.replace(/\\\$/g, '')

  // Count $$ pairs (display math) - odd count means we're inside $$...$$
  const displayMathMatches = withoutEscaped.match(/\$\$/g) || []
  const isInDisplayMath = displayMathMatches.length % 2 === 1

  // For inline math, remove all $$ first, then count remaining $
  // Odd count means we're inside $...$
  const withoutDisplayMath = withoutEscaped.replace(/\$\$/g, '')
  const inlineDollarCount = (withoutDisplayMath.match(/\$/g) || []).length
  const isInInlineMath = inlineDollarCount % 2 === 1

  // Return true if we're inside either display or inline math
  return isInDisplayMath || isInInlineMath
}

/** Applies **bold** formatting to the selection or inserts a placeholder. */
export const applyBold = (context: EditContext) => wrapSelection(context, '**', '**', 'text')

/** Applies *italic* formatting to the selection or inserts a placeholder. */
export const applyItalic = (context: EditContext) => wrapSelection(context, '*', '*', 'text')

/** Applies `inline code` formatting to the selection or inserts a placeholder. */
export const applyInlineCode = (context: EditContext) => wrapSelection(context, '`', '`', 'code')

/** Applies $inline math$ formatting to the selection or inserts a placeholder. */
export const applyInlineMath = (context: EditContext) => wrapSelection(context, '$', '$', 'x^2')
