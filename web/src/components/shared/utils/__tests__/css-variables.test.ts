import fs from 'fs'
import path from 'path'
import { fileURLToPath } from 'url'
import { describe, expect, it } from 'vitest'

import { CSS_LENGTH_VARIABLES } from '../css-variables'

/** The path to the app's global stylesheet. */
const GLOBALS_CSS = path.join(
  path.dirname(fileURLToPath(import.meta.url)),
  '..',
  '..',
  '..',
  '..',
  'app',
  'globals.css'
)

describe('CSS length variables', () => {
  // The stylesheet's text
  const stylesheet = fs.readFileSync(GLOBALS_CSS, 'utf8')

  /**
   * Finds every value the stylesheet declares for a variable.
   *
   * @param name - The variable.
   *
   * @returns The values as written, none when the stylesheet declares no such variable.
   */
  const declaredValues = (name: string): string[] =>
    [...stylesheet.matchAll(new RegExp(`(?:^|[{;\\s])${name}\\s*:\\s*([^;]+);`, 'gm'))].map(
      ([, value]) => value
    )

  /**
   * Finds the syntax the stylesheet registers a variable with.
   *
   * @param name - The variable.
   *
   * @returns The syntax, `undefined` for an unregistered variable.
   */
  const registeredSyntax = (name: string): string | undefined =>
    stylesheet.match(new RegExp(`@property\\s+${name}\\s*\\{[^}]*syntax:\\s*'([^']+)'`))?.[1]

  it.each(CSS_LENGTH_VARIABLES)('declares %s in globals.css', (name) => {
    // A declaration of the variable, so a rename in the stylesheet fails here
    expect(declaredValues(name)).not.toEqual([])
  })

  it.each(CSS_LENGTH_VARIABLES)('gives script %s in pixels', (name) => {
    // The values script can't read. A registered length computes to pixels, any other variable to its text as written
    const unreadableValues =
      registeredSyntax(name) === '<length>'
        ? []
        : declaredValues(name).filter((value) => !/^\d+px$/.test(value))

    // Script can read every value
    expect(unreadableValues).toEqual([])
  })

  // A browser test would miss a registered one, since Playwright's WebKit can't zoom a page the way Safari does
  it('sets scroll margins from unregistered variables, which a zoomed Safari scales once', () => {
    // The variables the stylesheet sets a scroll margin from
    const marginVariables = [...stylesheet.matchAll(/scroll-margin-top:\s*var\((--[\w-]+)\)/g)].map(
      ([, name]) => name
    )

    // The stylesheet sets at least one
    expect(marginVariables).not.toEqual([])

    // No such variable is registered
    expect(marginVariables.filter((name) => registeredSyntax(name) !== undefined)).toEqual([])
  })
})
