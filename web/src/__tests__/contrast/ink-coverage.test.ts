import fs from 'fs'
import path from 'path'
import { fileURLToPath } from 'url'
import { describe, expect, it } from 'vitest'

import { THEME } from './app-theme'
import { PAIRS } from './pairs'

/** The folder the app's components, hooks and styles live in. */
const SOURCE_ROOT = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', '..')

/** A text colour class, the token it names and any opacity step after it, behind any variant. */
const TEXT_COLOUR = /(?<![a-z0-9-])text-([a-z0-9-]+)(\/[a-z]+(?:-[a-z]+)*)?/g

/** The text colours the code writes that no pairing measures, each with why. */
const INKS_NOT_MEASURED: Record<string, string> = {
  'text-cover-ink':
    "Drawn on a news cover's paper, a literal colour in a style that no surface here names",
}

/**
 * Reads every source file of the app that is not a test.
 *
 * @returns Each file's text.
 */
function readSources(): string[] {
  // Each path under the source folder, relative to it
  const paths = fs.readdirSync(SOURCE_ROOT, { recursive: true, encoding: 'utf8' })

  // The scripts, components and styles outside the tests
  const sources = paths.filter(
    (file) => /\.(tsx?|css)$/.test(file) && !/__tests__|\.test\./.test(file)
  )

  // Their text
  return sources.map((file) => fs.readFileSync(path.join(SOURCE_ROOT, file), 'utf8'))
}

/** The text colours the code writes, as classes, each naming a token the theme declares. */
const USED_INKS = new Set(
  readSources().flatMap((source) =>
    [...source.matchAll(TEXT_COLOUR)]
      // Sizes and alignments share the prefix and name no colour
      .filter(([, token]) => THEME.colors.has(token))
      .map(([, token, step = '']) => `text-${token}${step}`)
  )
)

/** The text colours some pairing measures. */
const PAIRED_INKS = new Set(PAIRS.map((pair) => pair.ink).filter((ink) => ink.startsWith('text-')))

describe('the pairings against the code', () => {
  it('measures every text colour the code writes, or says why it does not', () => {
    // The colours the code writes that nothing measures and nothing excuses
    const unmeasured = [...USED_INKS].filter(
      (ink) => !PAIRED_INKS.has(ink) && !(ink in INKS_NOT_MEASURED)
    )

    // None: each belongs in a pair list, or in the exemptions with its reason
    expect(unmeasured).toEqual([])
  })

  it('measures and excuses no text colour the code no longer writes', () => {
    // The colours a pairing or an exemption names that no file writes
    const stale = [...PAIRED_INKS, ...Object.keys(INKS_NOT_MEASURED)].filter(
      (ink) => !USED_INKS.has(ink)
    )

    // None: a stale entry holds the place of a pairing that is gone
    expect(stale).toEqual([])
  })
})
