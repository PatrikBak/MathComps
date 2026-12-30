import {
  diffMarkdownLines,
  type MarkdownLineChange,
} from '@/components/shared/components/rich-math-editor/utils/line-diff'
import { LIST_MARKER_PREFIX_REGEX } from '@/components/shared/components/rich-math-editor/utils/preprocessors'
import type { ShownMarkdownLine } from '@/components/shared/components/rich-math-editor/utils/word-diff'
import { assertNever } from '@/components/shared/utils/assert-never'

import type { GradeScheme } from './grade-proposal-types'

/** Whether a line shown as each kind differs between the two schemes. */
const IS_CHANGED: Record<ShownMarkdownLine['kind'], boolean> = {
  same: false,
  added: true,
  removed: true,
  merged: true,
}

/** Whether a line shown as each kind stands in the newer scheme. */
const IS_IN_NEWER: Record<ShownMarkdownLine['kind'], boolean> = {
  same: true,
  added: true,
  removed: false,
  merged: true,
}

/** A line set as a heading: bold, a markdown heading, or ending in a colon, maybe inside a changed word's tag. */
const HEADING_LINE = /^(?:\*\*|#)|:(?:<\/(?:ins|del)>)?$/

/**
 * A suggestion whose scheme still reads as the problem's scheme does.
 */
type UnchangedScheme = {
  /** Which way the comparison came out. */
  kind: 'unchanged'
  /** The scheme. */
  scheme: GradeScheme
}

/**
 * A suggestion whose scheme was changed afterwards.
 */
type ChangedScheme = {
  /** Which way the comparison came out. */
  kind: 'changed'
  /** The scheme the suggestion was made by. */
  scheme: GradeScheme
  /** The problem's scheme as it reads now. */
  newerScheme: GradeScheme
  /** The later scheme line by line against the one the suggestion was made by. */
  lines: MarkdownLineChange[]
}

/**
 * How the scheme a suggestion was made by stands against the problem's scheme.
 */
export type SchemeComparison = UnchangedScheme | ChangedScheme

/**
 * Compares the scheme a suggestion was made by with the problem's later one. A later scheme differing only in
 * blank lines and trailing spaces counts as unchanged.
 *
 * @param scheme - The scheme the suggestion was made by.
 * @param newerScheme - The problem's later scheme; null where there is none.
 *
 * @returns Whether it changed, with what the reader needs either way.
 */
export function compareSchemes(
  scheme: GradeScheme,
  newerScheme: GradeScheme | null
): SchemeComparison {
  // Nothing later to compare with
  if (newerScheme === null) return { kind: 'unchanged', scheme }

  // Every line of the two
  const lines = diffMarkdownLines(scheme.text, newerScheme.text)

  // Changed once any line came or went
  const hasChanged = lines.some((line) => IS_CHANGED[line.kind])

  // The comparison, as whichever it came out
  return hasChanged
    ? { kind: 'changed', scheme, newerScheme, lines }
    : { kind: 'unchanged', scheme }
}

/**
 * Tells one change of a scheme from another, by the date and length of both its texts. The dates alone are not enough,
 * since several problems' schemes may carry the same ones.
 *
 * @param comparison - How a suggestion's scheme stands against the problem's.
 *
 * @returns The change's identifier; null where nothing changed.
 */
export function schemeChangeId(comparison: SchemeComparison): string | null {
  // The way the comparison came out
  switch (comparison.kind) {
    // No change to tell apart
    case 'unchanged':
      return null

    // Both texts, each by its date and length
    case 'changed':
      return [comparison.scheme, comparison.newerScheme]
        .map((scheme) => `${scheme.since}:${scheme.text.length}`)
        .join('>')

    // A comparison nothing here knows
    default:
      return assertNever(comparison)
  }
}

/**
 * How far a line is set in from the margin, by which one line stands under another.
 *
 * @param line - The line.
 *
 * @returns The number of spaces.
 */
function indentOf(line: ShownMarkdownLine): number {
  // What trimming the start takes off
  return line.text.length - line.text.trimStart().length
}

/**
 * Tells whether a scheme line opens a part of the scheme: a heading at the margin.
 *
 * @param line - The line.
 *
 * @returns Whether it opens a part.
 */
function opensPart(line: ShownMarkdownLine): boolean {
  // Bulleted lines and paragraphs belong to the part they stand in
  return (
    indentOf(line) === 0 &&
    !LIST_MARKER_PREFIX_REGEX.test(line.text) &&
    HEADING_LINE.test(line.text)
  )
}

/**
 * Tells whether the part under a heading holds a change. Headings stacked right under it belong to its part.
 *
 * @param rest - The lines after the heading.
 *
 * @returns Whether anything in the part changed.
 */
function hasChangeInPart(rest: readonly ShownMarkdownLine[]): boolean {
  // Where the part's own lines start, past the headings stacked under its opening
  const body = rest.findIndex((item) => IS_IN_NEWER[item.kind] && !opensPart(item))

  // Where the newer scheme's next part opens
  const end =
    body === -1
      ? -1
      : rest.findIndex(
          (item, position) => position > body && IS_IN_NEWER[item.kind] && opensPart(item)
        )

  // The lines of this part, the last one running to the end
  const part = rest.slice(0, end === -1 ? rest.length : end)

  // Where a heading struck since had started a part of its own
  const struckHeading = part.findIndex((item) => !IS_IN_NEWER[item.kind] && opensPart(item))

  // A line which came or was reworded counts, and one which went only from above that heading
  return part.some(
    (item, position) =>
      IS_CHANGED[item.kind] &&
      (IS_IN_NEWER[item.kind] || struckHeading === -1 || position < struckHeading)
  )
}

/**
 * Tells whether a line nested under another changed.
 *
 * @param line - The line above the nesting.
 * @param rest - The lines after it.
 *
 * @returns Whether anything under it changed.
 */
function hasChangeNested(line: ShownMarkdownLine, rest: readonly ShownMarkdownLine[]): boolean {
  // Where the nesting under the line ends
  const end = rest.findIndex((item) => indentOf(item) <= indentOf(line))

  // Anything changed before that
  return rest.slice(0, end === -1 ? rest.length : end).some((item) => IS_CHANGED[item.kind])
}

/**
 * Picks the changed lines of a scheme, each with what says which kind of line it is: the headings of its part, and the
 * lines it is nested under.
 *
 * @param lines - The scheme's lines as they are shown.
 *
 * @returns The changed lines and those above them, in order.
 */
export function changedLinesWithPartOpenings(
  lines: readonly ShownMarkdownLine[]
): ShownMarkdownLine[] {
  // Each line kept if it changed, or stands over a change
  return lines.filter((line, index) => {
    // A changed line always stays
    if (IS_CHANGED[line.kind]) return true

    // The lines after this one
    const rest = lines.slice(index + 1)

    // A heading stands over its whole part, any other line over what is nested under it
    return opensPart(line) ? hasChangeInPart(rest) : hasChangeNested(line, rest)
  })
}
