import { diffArrays } from 'diff'

import { assertNever } from '@/components/shared/utils/assert-never'

import type { MarkdownLineChange } from './line-diff'

/**
 * A line of a comparison as it is shown.
 */
export type ShownMarkdownLine = {
  /** A line as a whole, or both versions of a reworded one in one. */
  kind: MarkdownLineChange['kind'] | 'merged'
  /** The line's markdown, the changed words of a reworded line wrapped in `<del>` or `<ins>`. */
  text: string
}

/**
 * A line split into what says its place in the text and the words standing there.
 */
type SplitLine = {
  /** The indent and the list or heading marker. */
  opening: string
  /** The rest, word by word, the spaces between words included. */
  words: string[]
}

/**
 * A removed line and the added one it was reworded into, each by its place among the lines which went or came.
 */
type Rewording = {
  /** The old line's place among the removed ones. */
  removedIndex: number
  /** The new line's place among the added ones. */
  addedIndex: number
}

/** The share of their words two lines must have in common to count as one line reworded. */
const REWORDED_SHARE = 0.5

/** The indent of a line and its list or heading marker. */
const LINE_OPENING = /^\s*(?:(?:[-*+]|\d+\.|#{1,6})\s+)?/

/**
 * One piece of a line: an escaped character, a whole formula, a run of letters and digits, a run of spaces, a double
 * emphasis mark, or any other single character.
 */
const WORD = /\\.|\$(?:\\.|[^$\\])+\$|[\p{L}\p{M}\p{N}'’]+|\s+|\*\*|__|./gu

/** A piece which builds the markdown around words. */
const MARKUP = /^(?:\*\*|__|[*_~|<>[\]])$/

/** A piece which is only spaces. */
const SPACES = /^\s+$/

/**
 * Splits a line into its opening and its words.
 *
 * @param line - The line's markdown.
 *
 * @returns The two parts.
 */
function splitLine(line: string): SplitLine {
  // The indent and marker, empty for a plain line
  const opening = LINE_OPENING.exec(line)?.[0] ?? ''

  // Everything after them, piece by piece
  return { opening, words: line.slice(opening.length).match(WORD) ?? [] }
}

/**
 * The markdown a line is built of: its opening and every piece of markup in it.
 *
 * @param line - The line, split.
 *
 * @returns The pieces in order, as one string.
 */
function markupOf(line: SplitLine): string {
  // The opening, then the markup between the words
  return [line.opening, ...line.words.filter((word) => MARKUP.test(word))].join(' ')
}

/**
 * How much of their words two lines share, which is what makes one a rewording of the other. Lines built of different
 * markdown never are one, nor is a line holding code or a display formula, since a tag put inside either would be read
 * as its text.
 *
 * @param before - The older line.
 * @param after - The newer line.
 *
 * @returns The share, from 0 to 1; 0 where the two are not one line reworded.
 */
function rewordedShare(before: string, after: string): number {
  // Nothing can be marked inside code or a display formula
  if ([before, after].some((line) => line.includes('`') || line.includes('$$'))) return 0

  // Both lines apart
  const [older, newer] = [before, after].map(splitLine)

  // Two builds cannot be written as one line
  if (markupOf(older) !== markupOf(newer)) return 0

  // The words which carry meaning in each, spaces and punctuation left out
  const [olderWords, newerWords] = [older, newer].map((line) =>
    line.words.filter((word) => /[\p{L}\p{N}$]/u.test(word))
  )

  // How many of them the two share, in order
  const sharedCount = diffArrays(olderWords, newerWords)
    .filter((run) => !run.added && !run.removed)
    .reduce((count, run) => count + run.count, 0)

  // The shared ones against all of both
  const share = (2 * sharedCount) / (olderWords.length + newerWords.length)

  // Enough of the two lines' words in common
  return share >= REWORDED_SHARE ? share : 0
}

/**
 * Pairs the lines which went with those which came, keeping the order of both, so that the pairs share as many words
 * as they can.
 *
 * @param removed - The lines which went.
 * @param added - The lines which came.
 *
 * @returns The pairs, in reading order.
 */
function pairRewordings(removed: readonly string[], added: readonly string[]): Rewording[] {
  // The share of every old line with every new one
  const shares = removed.map((before) => added.map((after) => rewordedShare(before, after)))

  // The most the lines from each place on can share in all
  const totals = Array.from({ length: removed.length + 1 }, () =>
    new Array<number>(added.length + 1).fill(0)
  )

  // Filled from the ends of both
  for (let removedIndex = removed.length - 1; removedIndex >= 0; removedIndex--) {
    // Against every new line from the end
    for (let addedIndex = added.length - 1; addedIndex >= 0; addedIndex--) {
      // What these two lines share
      const share = shares[removedIndex][addedIndex]

      // Either line left alone, or the two paired
      totals[removedIndex][addedIndex] = Math.max(
        totals[removedIndex + 1][addedIndex],
        totals[removedIndex][addedIndex + 1],
        share > 0 ? share + totals[removedIndex + 1][addedIndex + 1] : 0
      )
    }
  }

  // The pairs behind the best total, and how far each side is read
  const pairs: Rewording[] = []
  let removedIndex = 0
  let addedIndex = 0

  // Until one side runs out
  while (removedIndex < removed.length && addedIndex < added.length) {
    // What the two next lines share, and the most there is to share from here
    const share = shares[removedIndex][addedIndex]
    const total = totals[removedIndex][addedIndex]

    // The two belong together
    if (share > 0 && total === share + totals[removedIndex + 1][addedIndex + 1]) {
      pairs.push({ removedIndex: removedIndex++, addedIndex: addedIndex++ })
    }
    // The old line has no new one
    else if (total === totals[removedIndex + 1][addedIndex]) removedIndex++
    // The new line has no old one
    else addedIndex++
  }

  // Every pair found
  return pairs
}

/**
 * Puts a tag around every stretch of words. Markup, and the spaces at a stretch's ends, stay outside.
 *
 * @param words - The pieces.
 * @param tag - The tag.
 *
 * @returns The pieces joined back, the stretches wrapped.
 */
function wrapStretches(words: readonly string[], tag: 'del' | 'ins'): string {
  // Which pieces are words
  const isWord = words.map((word) => !MARKUP.test(word) && !SPACES.test(word))

  // Which go inside a tag: the words, and the spaces with a word on both sides
  const isInside = words.map((word, index) =>
    SPACES.test(word) ? isWord[index - 1] && isWord[index + 1] : isWord[index]
  )

  // Every piece, with a tag opened or closed where a stretch starts or ends
  return words
    .map((word, index) => {
      const opening = isInside[index] && !isInside[index - 1] ? `<${tag}>` : ''
      const closing = isInside[index] && !isInside[index + 1] ? `</${tag}>` : ''
      return `${opening}${word}${closing}`
    })
    .join('')
}

/**
 * Writes both versions of a reworded line as one, each changed stretch struck out and followed by what replaced it.
 *
 * @param before - The older line.
 * @param after - The newer line.
 *
 * @returns The one line, built as the newer line is.
 */
function mergeRewording(before: string, after: string): string {
  // Both lines apart
  const older = splitLine(before)
  const newer = splitLine(after)

  // The runs of pieces both lines hold, only the newer one, or only the older one
  const runs = diffArrays(older.words, newer.words)

  // The pieces of the one line, and what went and came in the stretch being gathered
  const pieces = [newer.opening]
  let went: string[] = []
  let came: string[] = []

  // A function which writes the gathered stretch: what went, then what came in its place
  const flush = () => {
    // The old markup left out, the newer line's being the one written
    const struck = wrapStretches(
      went.map((word) => (MARKUP.test(word) ? ' ' : word)),
      'del'
    )
    const gained = wrapStretches(came, 'ins')

    // The struck words, only where there is one
    const shownStruck = struck.includes('<del>') ? struck : ''

    // Where there are both, one space between the two
    if (shownStruck !== '' && gained !== '') {
      pieces.push(shownStruck.trimEnd(), ' ', gained.trimStart())
    }
    // Where there is one alone, it stands as it is
    else pieces.push(shownStruck, gained)

    // Nothing gathered any more
    went = []
    came = []
  }

  // Every run in turn
  runs.forEach((run, index) => {
    // Pieces which only went
    if (run.removed) went.push(...run.value)
    // Pieces which only came
    else if (run.added) came.push(...run.value)
    // A space between two changes belongs to both, so they read as one stretch
    else if (index > 0 && index < runs.length - 1 && run.value.every((word) => SPACES.test(word))) {
      went.push(...run.value)
      came.push(...run.value)
    }
    // Pieces which stayed end the stretch
    else {
      flush()
      pieces.push(...run.value)
    }
  })

  // The stretch at the very end
  flush()

  // The line put together
  return pieces.join('')
}

/**
 * Finds the reworded lines among the removed and added ones, and marks the words which changed in them. A removed line
 * and an added one are a rewording where they stand between the same two unchanged lines, are built of the same
 * markdown and share enough words.
 *
 * @param lines - The lines of a comparison.
 *
 * @returns The lines to show, in reading order.
 */
export function markRewordedLines(lines: readonly MarkdownLineChange[]): ShownMarkdownLine[] {
  // The lines to show, and the changed ones gathered since the last line which stayed
  const shown: ShownMarkdownLine[] = []
  let removed: string[] = []
  let added: string[] = []

  // A function which writes the gathered lines which have no partner
  const showAlone = (removedAlone: string[], addedAlone: string[]) => {
    shown.push(...removedAlone.map((text) => ({ kind: 'removed' as const, text })))
    shown.push(...addedAlone.map((text) => ({ kind: 'added' as const, text })))
  }

  // A function which pairs up the gathered lines and writes them out
  const flush = () => {
    // How far each side is written out
    let removedIndex = 0
    let addedIndex = 0

    // Every rewording, behind the lines ahead of it
    for (const pair of pairRewordings(removed, added)) {
      // The lines ahead of the pair
      showAlone(
        removed.slice(removedIndex, pair.removedIndex),
        added.slice(addedIndex, pair.addedIndex)
      )

      // Both versions as one line
      const text = mergeRewording(removed[pair.removedIndex], added[pair.addedIndex])
      shown.push({ kind: 'merged', text })

      // On past the pair
      removedIndex = pair.removedIndex + 1
      addedIndex = pair.addedIndex + 1
    }

    // The lines after the last rewording
    showAlone(removed.slice(removedIndex), added.slice(addedIndex))

    // Nothing gathered any more
    removed = []
    added = []
  }

  // Every line in turn
  for (const line of lines) {
    // The way the line changed
    switch (line.kind) {
      // Gathered until the next line which stayed
      case 'removed':
        removed.push(line.text)
        break

      // Gathered too
      case 'added':
        added.push(line.text)
        break

      // The gathered ones are written out ahead of a line which stayed
      case 'same':
        flush()
        shown.push({ kind: 'same', text: line.text })
        break

      // A change nothing here knows
      default:
        assertNever(line.kind)
    }
  }

  // The lines gathered at the very end
  flush()

  // Everything to show
  return shown
}
