/**
 * The shapes the rich math editor's text transforms read and return.
 */

/**
 * The editor's text and selection, which a text transform edits.
 */
export type EditContext = {
  /** Where the selection starts, or the caret when nothing is selected */
  start: number
  /** Where the selection ends, equal to the start when nothing is selected */
  end: number
  /** The selected text, empty when nothing is selected */
  selectedText: string
  /** The editor's whole text */
  fullText: string
}

/**
 * What a text transform leaves in the editor.
 */
export type EditResult = {
  /** The editor's whole text after the edit */
  newText: string
  /** Where the caret goes, or where the selection starts when the edit selects text */
  cursorPosition: number
  /** Where the selection ends, when the edit selects text */
  selectionEnd?: number
}

/**
 * The localized text the transforms write into the editor.
 */
export type TransformLabels = {
  /** The title of a spoiler block, such as "Hidden text" */
  spoilerLabel: string
  /** The content of a spoiler block when nothing is selected */
  spoilerPlaceholder: string
  /** The text of a heading put on a blank line */
  headingPlaceholder: string
}
