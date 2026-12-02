/**
 * The shapes the rich math editor's text transforms read and return.
 */

/**
 * Context passed to text edit transformers.
 * Contains all information about the current textarea state.
 */
export type EditContext = {
  /** Cursor/selection start position (0-indexed) */
  start: number
  /** Cursor/selection end position (0-indexed) */
  end: number
  /** Currently selected text (empty string if no selection) */
  selectedText: string
  /** Full text content of the textarea */
  fullText: string
}

/**
 * Result of a text transformation operation.
 */
export type EditResult = {
  /** The new complete text content after transformation */
  newText: string
  /** Position where the cursor should be placed after the edit */
  cursorPosition: number
  /** Optional end position for text selection (if different from cursorPos) */
  selectionEnd?: number
}

/**
 * Labels required for localized text transforms.
 * These strings are inserted directly into the editor content and should be translated.
 */
export type TransformLabels = {
  /** Label shown in spoiler block header, e.g., "Hidden text" */
  spoilerLabel: string
  /** Placeholder text inside spoiler when nothing is selected, e.g., "hidden content" */
  spoilerPlaceholder: string
  /** Placeholder text for empty heading, e.g., "Heading" */
  headingPlaceholder: string
}
