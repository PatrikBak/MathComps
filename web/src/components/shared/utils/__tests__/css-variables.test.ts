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

  it.each(CSS_LENGTH_VARIABLES)('declares %s in globals.css', (name) => {
    // A declaration of the variable, so a rename in the stylesheet fails here
    expect(stylesheet).toMatch(new RegExp(`(^|[{;\\s])${name}\\s*:`, 'm'))
  })
})
