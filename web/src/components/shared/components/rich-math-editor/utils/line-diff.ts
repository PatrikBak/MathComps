import { diffArrays } from 'diff'

import { isInMathMode } from './math-delimiters'
import { LIST_MARKER_PREFIX_REGEX } from './preprocessors'

/**
 * A line of a markdown text, compared with an older version of the text.
 */
export type MarkdownLineChange = {
  /** Whether both versions hold the line, only the newer one, or only the older one. */
  kind: 'same' | 'added' | 'removed'
  /** The line's markdown; a formula written over several lines, or a line wrapped onto indented ones, counts as one. */
  text: string
}

/** A line set in from the margin, with something written on it. */
const INDENTED_TEXT = /^\s+\S/

/**
 * Splits markdown into the lines two versions are compared by. Blank lines are dropped.
 *
 * @param markdown - The markdown.
 *
 * @returns Its lines, in order.
 */
function comparableLines(markdown: string): string[] {
  // The lines as written, with what runs over several joined back into one
  const lines = markdown.split('\n').reduce<string[]>((joined, line) => {
    // The line gathered last
    const previous = joined.at(-1)

    // Whether this line wraps the text above it: set in, with no list marker of its own
    const isWrapped = INDENTED_TEXT.test(line) && !LIST_MARKER_PREFIX_REGEX.test(line)

    // A formula left open goes on here, and so does a wrapped line
    if (
      previous !== undefined &&
      (isInMathMode(previous) || (isWrapped && previous.trim() !== ''))
    ) {
      return [...joined.slice(0, -1), `${previous}\n${line}`]
    }

    // Any other line stands alone
    return [...joined, line]
  }, [])

  // Without blank lines, and without the spaces a line happens to end in
  return lines.map((line) => line.trimEnd()).filter((line) => line !== '')
}

/**
 * Compares two versions of a markdown text line by line. Nothing is compared inside a line, so a reworded one reads
 * as the old line removed and the new one added after it.
 *
 * @param before - The older version.
 * @param after - The newer version.
 *
 * @returns Every line of both, in reading order.
 */
export function diffMarkdownLines(before: string, after: string): MarkdownLineChange[] {
  // The runs of lines both versions hold, only the newer one, or only the older one
  const runs = diffArrays(comparableLines(before), comparableLines(after))

  // Every line of every run, marked the way its run is
  return runs.flatMap((run) => {
    // How the lines of this run changed
    const kind = run.added ? 'added' : run.removed ? 'removed' : 'same'

    // Each line with the mark
    return run.value.map((line): MarkdownLineChange => ({ kind, text: line }))
  })
}
