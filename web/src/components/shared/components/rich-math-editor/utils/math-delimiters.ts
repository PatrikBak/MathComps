/**
 * Math-delimiter checks for markdown+TeX: whether the dollars balance, and whether a caret sits
 * inside a formula.
 *
 * The balance check exists because `remark-math` pairs `$` greedily left to right. A single missing
 * `$` turns the leftover delimiter into a literal dollar and silently re-pairs everything after it,
 * and no KaTeX error fires. An odd count of unescaped `$` outside code catches that missing
 * delimiter, and in CS/SK math text, where a literal `$` is almost never meant, it is a strong signal.
 */

import remarkParse from 'remark-parse'
import { unified } from 'unified'
import { visit } from 'unist-util-visit'

/** A plain markdown parser — no math plugin, so `$` stays as ordinary text. */
const markdownProcessor = unified().use(remarkParse)

/**
 * Drops every escaped dollar from a raw text, so each `$` left is a math delimiter. A backslash
 * escapes the character after it, so in `\\$` the backslash is the escaped one and the dollar stays.
 *
 * @param text - A raw source text, escape backslashes intact.
 *
 * @returns The text without its escaped dollars.
 */
function withoutEscapedDollars(text: string): string {
  // Read the escapes left to right, dropping an escaped dollar and keeping an escaped backslash
  return text.replace(/\\\\|\\\$/g, (escape) => (escape === '\\$' ? '' : escape))
}

/**
 * Counts the unescaped `$` characters in a raw text slice.
 *
 * @param slice - A raw source slice, escape backslashes intact.
 *
 * @returns The number of unescaped `$` in the slice.
 */
function countUnescapedDollars(slice: string): number {
  // Every dollar left once the escaped ones are gone
  return (withoutEscapedDollars(slice).match(/\$/g) ?? []).length
}

/**
 * Reports whether a caret placed after a text sits inside a formula. Display math can run across
 * paragraphs, so every `$$` before the caret counts. Inline math ends at a blank line, so only the
 * dollars in the caret's own paragraph do.
 *
 * @param textBefore - The text before the caret.
 *
 * @returns Whether the caret sits inside inline or display math.
 */
export function isInMathMode(textBefore: string): boolean {
  // The text with its math delimiters as the only dollars left
  const delimited = withoutEscapedDollars(textBefore)

  // An odd number of `$$` leaves a display formula open
  const isInDisplayMath = (delimited.match(/\$\$/g) ?? []).length % 2 === 1

  // The caret's paragraph, everything after the last blank line
  const paragraph = delimited.replace(/^[\s\S]*\n[ \t]*\n/, '')

  // An odd number of dollars in the paragraph leaves an inline formula open, a `$$` adding two
  const isInInlineMath = (paragraph.match(/\$/g) ?? []).length % 2 === 1

  // Inside either kind of formula
  return isInDisplayMath || isInInlineMath
}

/**
 * Reports whether a markdown string has an odd number of unescaped `$` math
 * delimiters outside of code, which means a delimiter is missing or unmatched.
 *
 * Parsing to an mdast tree and visiting only `text` nodes drops `$` inside
 * inline code (`` `…` ``) and fenced code, where a dollar is literal. Each text
 * node is re-sliced from the raw source by its position offsets so escape
 * backslashes — which the parser strips from the node value — are still visible.
 *
 * Catches a *missing* delimiter (odd count), not a *misplaced-but-even* one.
 *
 * @param markdown - The markdown+TeX string to check.
 *
 * @returns `true` when the unescaped-`$` count is odd.
 */
export function hasUnbalancedDollars(markdown: string): boolean {
  // Parse so only genuine text nodes — never code — are inspected
  const tree = markdownProcessor.parse(markdown)
  let total = 0

  // Sum unescaped `$` across every text node, read from the raw source to keep escapes
  visit(tree, 'text', (node) => {
    // Synthetic nodes without positions never occur from a parse, but guard rather than assume offsets
    const start = node.position?.start.offset
    const end = node.position?.end.offset
    if (start === undefined || end === undefined) return

    // Accumulate dollars from the current slice
    total += countUnescapedDollars(markdown.slice(start, end))
  })

  // An odd total means one delimiter has no partner
  return total % 2 === 1
}
