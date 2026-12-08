import { blend, type Rgb, wcagContrast } from 'culori'
import { describe, expect, it } from 'vitest'

import { readPropertyColors, resolveClassColor, resolveColorValue } from '../theme-colors'
import { APP_STYLESHEET, THEME } from './app-theme'
import { PAIRS } from './pairs'
import { FOCUS_MARK_SURFACES, type Need, over, PAGE, type Pair, type Surface } from './surfaces'

/** The lowest contrast WCAG 2.2 AA allows for each need. */
const MINIMUM_CONTRAST: Record<Need, number> = { text: 4.5, large: 3, icon: 3, edge: 3 }

/** What a colour is drawn as, for each need, as a test names it. */
const DRAWN_AS: Record<Need, string> = {
  text: 'text',
  large: 'large text',
  icon: 'an icon',
  edge: 'an edge',
}

/** The page backdrop's gradient stops, each a colour some text on the page can sit on. */
const PAGE_STOPS = readPropertyColors(APP_STYLESHEET, '--page-backdrop').map((stop) =>
  resolveColorValue(THEME, stop)
)

/**
 * The contrast of a colour drawn on a surface, at the stop of the page's gradient where it is lowest.
 *
 * @param ink - The colour, with its alpha.
 * @param surfaceUnder - What it is drawn on.
 * @returns The lowest WCAG contrast ratio.
 */
function lowestContrast(ink: Rgb, surfaceUnder: Surface): number {
  // The surface's fills, each resolved to its colour
  const fills = surfaceUnder.fills.map((fill) => resolveClassColor(THEME, fill))

  // The ratio over each stop of the page, the lowest kept
  return Math.min(
    ...PAGE_STOPS.map((stop) => {
      // The surface as the browser paints it over this stop, each fill laid over the one beneath
      const backdrop = blend([stop, ...fills], 'normal')

      // The colour as it shows over that, its own alpha letting the backdrop through
      const shown = blend([backdrop, ink], 'normal')

      // The two compared
      return wcagContrast(shown, backdrop)
    })
  )
}

/**
 * The colour a pairing draws, dimmed by the element around it when there is one. Only the colour is dimmed,
 * though the element's fills dim too, so the ratio comes out low and never passes a failing pair.
 *
 * @param pair - The pairing.
 * @returns The colour, with its alpha.
 */
function inkOf(pair: Pair): Rgb {
  // The class's own colour
  const ink = resolveClassColor(THEME, pair.ink)

  // Faded by the dimmed element's opacity
  return { ...ink, alpha: ink.alpha * (pair.dim ?? 1) }
}

/**
 * A pairing's name in the test run: the colour, what it is drawn as, any dim, the surface and where it appears.
 *
 * @param pair - The pairing.
 * @returns The name.
 */
function nameOf(pair: Pair): string {
  // The dim, read as a percentage, when the pairing has one
  const dim = pair.dim === undefined ? '' : ` dimmed to ${Math.round(pair.dim * 100)}%`

  // Every part, in reading order
  return `${pair.ink} as ${DRAWN_AS[pair.need]}${dim} on ${pair.surface.name} (${pair.where})`
}

describe('contrast of every colour on what it is drawn on', () => {
  it.each(PAIRS.map((pair) => [nameOf(pair), pair] as const))('%s', (_name, pair) => {
    // The pairing's contrast
    const ratio = lowestContrast(inkOf(pair), pair.surface)

    // At least what its need allows
    expect(ratio, `${ratio.toFixed(2)}:1`).toBeGreaterThanOrEqual(MINIMUM_CONTRAST[pair.need])
  })

  it.each(FOCUS_MARK_SURFACES.map((surfaceUnder) => [surfaceUnder.name, surfaceUnder] as const))(
    'the keyboard focus mark on %s',
    (_name, surfaceUnder) => {
      // The mark's colour, the one the focus outline names
      const [mark] = readPropertyColors(APP_STYLESHEET, '--focus-outline')

      // Its contrast
      const ratio = lowestContrast(resolveColorValue(THEME, mark), surfaceUnder)

      // At least what an edge needs
      expect(ratio, `${ratio.toFixed(2)}:1`).toBeGreaterThanOrEqual(MINIMUM_CONTRAST.edge)
    }
  )
})

describe('the contrast measure', () => {
  it('counts the see-through share of an ink', () => {
    // Foreground at 5%, which barely shows over the page
    const ratio = lowestContrast(resolveClassColor(THEME, 'text-hover'), PAGE)

    // Far short of what text needs
    expect(ratio).toBeLessThan(MINIMUM_CONTRAST.text)
  })

  it("lays a surface's fills under the ink", () => {
    // Foreground drawn on a fill of foreground, where nothing could be told apart
    const ratio = lowestContrast(
      resolveClassColor(THEME, 'text-foreground'),
      over(PAGE, 'bg-foreground')
    )

    // The same colour on itself
    expect(ratio).toBeCloseTo(1)
  })

  it('fades an ink by the element around it', () => {
    // Foreground, the strongest ink there is, in an element nearly invisible
    const faded = inkOf({
      ink: 'text-foreground',
      surface: PAGE,
      need: 'text',
      where: 'a nearly invisible element',
      dim: 0.05,
    })

    // Far short of what text needs
    expect(lowestContrast(faded, PAGE)).toBeLessThan(MINIMUM_CONTRAST.text)
  })
})
