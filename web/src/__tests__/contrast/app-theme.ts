import fs from 'fs'
import { createRequire } from 'module'
import path from 'path'
import { fileURLToPath } from 'url'

import { readTheme } from '../theme-colors'

/** The app's global stylesheet, which declares the theme's own tokens. */
export const APP_STYLESHEET = fs.readFileSync(
  path.join(path.dirname(fileURLToPath(import.meta.url)), '..', '..', 'app', 'globals.css'),
  'utf8'
)

/** Tailwind's default theme, which declares the palette the tokens name. */
const TAILWIND_THEME = fs.readFileSync(
  createRequire(import.meta.url).resolve('tailwindcss/theme.css'),
  'utf8'
)

/** The theme, Tailwind's palette under the app's tokens. */
export const THEME = readTheme([TAILWIND_THEME, APP_STYLESHEET])
