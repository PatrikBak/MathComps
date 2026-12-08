import { describe, expect, it } from 'vitest'

import { readPropertyColors, readTheme, resolveClassColor } from './theme-colors'

/** Stylesheets declaring tokens in each form a theme writes them in, the way Tailwind's and the app's do. */
const STYLESHEETS = [
  `@theme default {
    @keyframes spin { to { transform: rotate(360deg); } }
    --color-ink: #808080;
    --color-paper: #ffffff;
    --color-vivid: oklch(63.7% 0.237 25.331);
    --color-glass: rgba(0, 0, 0, 0.4);
  }`,
  `@theme {
    --color-paper: #000000;
    --color-alias: var(--color-ink);
    --color-quarter: color-mix(in oklab, var(--color-ink) 25%, transparent);
    --color-stepped: color-mix(in oklab, var(--color-ink) var(--opacity-tint), transparent);
    --opacity-tint: 15%;
  }
  @utility over-card {
    --color-paper: #ff0000;
  }
  :root {
    --backdrop: radial-gradient(ellipse at top, var(--color-ink) 0%, var(--color-paper) 50%);
  }`,
]

describe('theme colours', () => {
  // The fixture's theme
  const theme = readTheme(STYLESHEETS)

  it("takes a token from the last @theme declaring it, never from a utility's override", () => {
    // The paper, declared white, then black, then red inside a utility
    const paper = resolveClassColor(theme, 'bg-paper')

    // Black, the later @theme's value
    expect(paper).toMatchObject({ r: 0, g: 0, b: 0, alpha: 1 })
  })

  it('reads a token aliased or mixed with transparent as the colour it names, at its share of the mix', () => {
    // The ink itself, for comparison
    const ink = resolveClassColor(theme, 'text-ink')

    // The alias is the ink outright
    expect(resolveClassColor(theme, 'text-alias')).toEqual(ink)

    // A mix with a written percentage keeps the ink's channels at that alpha
    expect(resolveClassColor(theme, 'bg-quarter')).toEqual({ ...ink, alpha: 0.25 })

    // A mix naming an opacity step takes the step's value
    expect(resolveClassColor(theme, 'bg-stepped').alpha).toBeCloseTo(0.15)
  })

  it("scales a token's alpha by a named step", () => {
    // A step on an opaque token is the step itself
    expect(resolveClassColor(theme, 'bg-ink/tint').alpha).toBeCloseTo(0.15)

    // A step on a token that is already see-through multiplies the two
    expect(resolveClassColor(theme, 'border-quarter/tint').alpha).toBeCloseTo(0.25 * 0.15)
  })

  it('refuses a colour or step the theme never declares', () => {
    // A misspelt colour
    expect(() => resolveClassColor(theme, 'text-inky')).toThrow()

    // A step no @theme declares
    expect(() => resolveClassColor(theme, 'bg-ink/faint')).toThrow()

    // A class that names no colour at all
    expect(() => resolveClassColor(theme, 'shadow-ink')).toThrow()
  })

  it('reads a colour written out in sRGB, with the alpha it was written with', () => {
    // A palette colour in oklch, mapped into sRGB
    const vivid = resolveClassColor(theme, 'text-vivid')

    // Its three channels, and opaque
    expect(vivid.r).toBeCloseTo(0.984, 2)
    expect(vivid.g).toBeCloseTo(0.173, 2)
    expect(vivid.b).toBeCloseTo(0.212, 2)
    expect(vivid.alpha).toBe(1)

    // A colour written with an alpha keeps it
    expect(resolveClassColor(theme, 'bg-glass').alpha).toBeCloseTo(0.4)
  })

  it('ignores whatever a comment says, a declaration or a brace', () => {
    // A theme whose comment holds a declaration of the same token and a stray brace
    const commented = readTheme([`@theme { --color-ink: #808080; /* --color-ink: #ffffff; { */ }`])

    // The live declaration stands
    expect(resolveClassColor(commented, 'text-ink')).toEqual(resolveClassColor(theme, 'text-ink'))
  })

  it('refuses an @theme block that never closes', () => {
    // A sheet cut off inside its block
    expect(() => readTheme(['@theme { --color-ink: #808080;'])).toThrow()
  })

  it('reads the colours a custom property names, in their order', () => {
    // The backdrop's stops
    const stops = readPropertyColors(STYLESHEETS[1], '--backdrop')

    // The ink at the top, then the paper
    expect(stops).toEqual(['var(--color-ink)', 'var(--color-paper)'])
  })

  it('refuses a custom property it cannot read every colour of', () => {
    // A function which writes a sheet declaring the backdrop as the given value
    const sheetWith = (value: string) => `:root { --backdrop: ${value}; }`

    // A property the sheet never declares
    expect(() => readPropertyColors(sheetWith('none'), '--missing')).toThrow()

    // A gradient whose stops are written out, which no token stands for
    expect(() =>
      readPropertyColors(sheetWith('radial-gradient(#1e1b4b 0%, #020617 50%)'), '--backdrop')
    ).toThrow()

    // A gradient with one stop written out beside a token, which would read as one stop
    expect(() =>
      readPropertyColors(sheetWith('linear-gradient(var(--color-ink), #020617)'), '--backdrop')
    ).toThrow()

    // A value naming no colour at all
    expect(() => readPropertyColors(sheetWith('none'), '--backdrop')).toThrow()
  })
})
