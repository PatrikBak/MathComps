import { type EditContext, type TransformLabels } from '../../utils/transform-types'

/** The localized text the transforms write, worded for tests. */
export const mockLabels: TransformLabels = {
  spoilerLabel: 'Hidden text',
  spoilerPlaceholder: 'hidden content',
  headingPlaceholder: 'Heading',
}

/**
 * Builds the editor context a transform is applied to.
 *
 * @param fullText - Everything in the editor.
 * @param start - Where the selection starts.
 * @param end - Where the selection ends.
 *
 * @returns The context.
 */
export function createContext(fullText: string, start: number, end: number = start): EditContext {
  // The context, with the selection read off the text
  return {
    fullText,
    start,
    end,
    selectedText: fullText.substring(start, end),
  }
}
