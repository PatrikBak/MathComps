import { opacityOf } from '../theme-colors'
import { THEME } from './app-theme'

/**
 * What a pairing is held to, by WCAG 2.2 AA: body text, large text (24px, or 18.66px bold), an icon that carries
 * meaning, or the edge that shows a field has the focus. The resting edge of a field, a checkbox or a radio is
 * exempt: it is faint by choice, under the 3:1 AA asks.
 */
export type Need = 'text' | 'large' | 'icon' | 'edge'

/**
 * A stack of fills something is drawn on, from the page up.
 */
export type Surface = {
  /** What the stack is, as a test names it. */
  name: string
  /** Each fill's class, the lowest first. The page's own backdrop lies under the first. */
  fills: readonly string[]
}

/**
 * A colour drawn on a surface somewhere on the site. List a component's pairing under the pointer and in its
 * dim too, since a pairing that holds at rest can fail in either.
 */
export type Pair = {
  /** The colour's class, such as `text-muted` or `border-focus-light`, with any variant such as `hover:` left off. */
  ink: string
  /** What the colour is drawn on. */
  surface: Surface
  /** What the pairing is held to. */
  need: Need
  /** One component where the pairing appears. */
  where: string
  /** The opacity of a dimmed element around the colour, when there is one. */
  dim?: number
}

/**
 * A surface lying straight on the page.
 *
 * @param name - What the surface is.
 * @param fills - Its fills' classes, the lowest first.
 * @returns The surface.
 */
function surface(name: string, ...fills: string[]): Surface {
  // The stack as given
  return { name, fills }
}

/**
 * A surface with more fills over it, such as a row under the pointer or a tinted badge.
 *
 * @param base - The surface underneath.
 * @param fills - The fills over it, the lowest first.
 * @returns The stacked surface, named after both.
 */
export function over(base: Surface, ...fills: string[]): Surface {
  // The base's fills, then the new ones
  return { name: [base.name, ...fills].join(' > '), fills: [...base.fills, ...fills] }
}

/**
 * The pairings of several colours drawn on one surface, all held to one need.
 *
 * @param surfaceUnder - What the colours are drawn on.
 * @param need - What they are held to.
 * @param inks - Each colour's class, keyed to one component where it appears.
 * @returns One pairing per colour.
 */
export function on(surfaceUnder: Surface, need: Need, inks: Record<string, string>): Pair[] {
  // One pairing per colour
  return Object.entries(inks).map(([ink, where]) => ({ ink, surface: surfaceUnder, need, where }))
}

/** The opacity of an element set back with `opacity-dim`, as the theme declares it. */
const DIM = opacityOf(THEME, 'dim')

/**
 * The pairings of several colours drawn inside an element set back with `opacity-dim`.
 *
 * @param surfaceUnder - What the colours are drawn on.
 * @param need - What they are held to.
 * @param inks - Each colour's class, keyed to one component where it appears.
 * @returns One pairing per colour.
 */
export function dimmed(surfaceUnder: Surface, need: Need, inks: Record<string, string>): Pair[] {
  // The pairings, each carrying the dim
  return on(surfaceUnder, need, inks).map((pair) => ({ ...pair, dim: DIM }))
}

/** The page itself, its backdrop and nothing over it. */
export const PAGE = surface('the page')

/** A bar in the page's own background, over whatever scrolls under it. */
export const BAR = surface('a bar', 'bg-background')

/** A panel washed over the page. */
export const PANEL = surface('a panel', 'bg-panel')

/** A card over the page, a step firmer than a panel. */
export const CARD = surface('a card', 'bg-card')

/**
 * The phone's sheet, a card over the scrim that dims the page. Its card is see-through over whatever scrolls
 * behind it, so light content there (a white figure) lowers the text on it below what is held here, as it does
 * for text on a photo.
 */
export const SHEET = surface('the sheet', 'bg-scrim', 'bg-card')

/** A dialog, its solid panel over the scrim that dims the page. */
export const DIALOG = surface('a dialog', 'bg-scrim', 'bg-surface')

/** A menu, popover or tooltip, solid and a step above the page. */
export const MENU = surface('a menu', 'bg-surface-raised')

/** A solid panel in the surface colour, a step lighter than a menu. */
export const SOLID = surface('a solid panel', 'bg-surface')

/** Every surface a control can sit on when the keyboard focus mark is drawn round it. */
export const FOCUS_MARK_SURFACES: readonly Surface[] = [
  PAGE,
  BAR,
  PANEL,
  CARD,
  SHEET,
  DIALOG,
  MENU,
  SOLID,
  over(DIALOG, 'bg-wash'),
]
