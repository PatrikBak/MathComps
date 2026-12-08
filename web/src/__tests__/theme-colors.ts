import { parse, type Rgb, toGamut } from 'culori'

/**
 * The colour and opacity tokens a Tailwind theme declares, each still in the CSS it was written in.
 */
export type Theme = {
  /** Each `--color-*` token's value, keyed by the name after `--color-`. */
  colors: ReadonlyMap<string, string>
  /** Each `--opacity-*` step's value, keyed by the name after `--opacity-`. */
  opacities: ReadonlyMap<string, string>
}

/** An sRGB colour that always carries its alpha, which culori leaves off an opaque one. */
type RgbWithAlpha = Rgb & Required<Pick<Rgb, 'alpha'>>

/** A colour utility's prefix, before the token it names. */
const COLOR_UTILITY =
  /^(?:text|bg|border|ring|outline|placeholder|divide|fill|stroke|decoration)-(.+)$/

/** A token reached through `var()`. */
const VAR_REFERENCE = /^var\(--color-([a-z0-9-]+)\)$/

/** A token mixed with transparent, which is how a theme writes a see-through colour. */
const MIX_WITH_TRANSPARENT = /^color-mix\(in oklab,\s*(.+?)\s+(\S+),\s*transparent\)$/

/** A percentage. */
const PERCENTAGE = /^(\d+(?:\.\d+)?)%$/

/** A step reached through `var()`. */
const OPACITY_REFERENCE = /^var\(--opacity-([a-z0-9-]+)\)$/

/** A comment in a stylesheet, which can say anything, a declaration or a brace included. */
const COMMENT = /\/\*[\s\S]*?\*\//g

/** A colour written out in place of a token: a hex code or a colour function. */
const LITERAL_COLOR = /#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color(?:-mix)?)\(/i

/** Maps any colour into sRGB the way CSS does, so a wide-gamut token lands on a colour a screen shows. */
const toSrgb = toGamut('rgb', 'oklch')

/**
 * Reads the colour and opacity tokens of every `@theme` block in the stylesheets. A later sheet's token wins
 * over an earlier one's, the way Tailwind layers its default theme under the app's own.
 *
 * @param stylesheets - The stylesheets' text, in the order Tailwind reads them.
 * @returns The tokens they declare.
 */
export function readTheme(stylesheets: readonly string[]): Theme {
  // Each token declared in each @theme block of each sheet, in the order Tailwind reads them
  const declarations = stylesheets
    .flatMap(themeBlocks)
    .flatMap((block) => [...block.matchAll(/--(color|opacity)-([a-z0-9-]+)\s*:\s*([^;]+);/g)])

  // A function which gathers the tokens of one kind, a later declaration overwriting an earlier one
  const tokensOfKind = (tokenKind: string) =>
    new Map(
      declarations
        .filter(([, kind]) => kind === tokenKind)
        .map(([, , name, value]): [string, string] => [name, value.trim()])
    )

  // The theme
  return { colors: tokensOfKind('color'), opacities: tokensOfKind('opacity') }
}

/**
 * Cuts the bodies of a stylesheet's `@theme` blocks out of it, nested blocks such as `@keyframes` included.
 *
 * @param stylesheet - The stylesheet's text.
 * @returns Each block's body.
 */
function themeBlocks(stylesheet: string): string[] {
  // The sheet as the browser reads it, with no comment in it
  const css = stylesheet.replace(COMMENT, '')

  // Each block's opening brace, after its @theme prelude
  const openings = [...css.matchAll(/@theme[^{;]*\{/g)].map(
    (match) => match.index + match[0].length
  )

  // Each body, read up to the brace that closes it
  return openings.map((start) => {
    // How deep in braces the scan is, starting inside the block
    let depth = 1

    // The scan's position
    let position = start

    // Walk to the matching closing brace, or to the end of the sheet
    while (depth > 0 && position < css.length) {
      // A brace nests or closes, anything else is passed over
      depth += css[position] === '{' ? 1 : css[position] === '}' ? -1 : 0
      position++
    }

    // A block that never closes is a sheet this reader can't trust
    if (depth > 0) {
      throw new Error('An @theme block never closes')
    }

    // The text between the braces
    return css.slice(start, position - 1)
  })
}

/**
 * Resolves a colour utility class, such as `text-muted`, `bg-panel` or `border-error/tint`, to the colour
 * it paints.
 *
 * @param theme - The theme the class reads.
 * @param className - The class, with any variant prefix such as `hover:` left off.
 * @returns The colour in sRGB, with its alpha.
 */
export function resolveClassColor(theme: Theme, className: string): RgbWithAlpha {
  // The token and modifier after the utility's prefix
  const tokenAndModifier = COLOR_UTILITY.exec(className)?.[1]

  // A class that names no colour utility has nothing to resolve
  if (tokenAndModifier === undefined) {
    throw new Error(`${className} is not a colour utility`)
  }

  // The token, and the opacity modifier after its slash if there is one
  const [token, modifier] = tokenAndModifier.split('/')

  // The token's own colour
  const color = resolveToken(theme, token)

  // Without a modifier the token paints as it is, and with one its own alpha is scaled
  return modifier === undefined
    ? color
    : { ...color, alpha: color.alpha * opacityOf(theme, modifier) }
}

/**
 * Resolves a CSS colour value as a theme writes it: a literal colour, a `var()` naming a token, or a token mixed
 * with transparent.
 *
 * @param theme - The theme the value reads.
 * @param value - The CSS value.
 * @returns The colour in sRGB, with its alpha.
 */
export function resolveColorValue(theme: Theme, value: string): RgbWithAlpha {
  // A token named through var()
  const reference = VAR_REFERENCE.exec(value)

  // That token's colour
  if (reference !== null) {
    return resolveToken(theme, reference[1])
  }

  // A colour mixed with transparent
  const mix = MIX_WITH_TRANSPARENT.exec(value)

  // A mix keeps the colour and scales its alpha
  if (mix !== null) {
    // The colour being mixed
    const color = resolveColorValue(theme, mix[1])

    // Its alpha scaled by its share of the mix
    return { ...color, alpha: color.alpha * percentageOf(theme, mix[2]) }
  }

  // A literal colour, such as oklch() or a hex code
  const literal = parse(value)

  // Nothing parses it, so no colour is known
  if (literal === undefined) {
    throw new Error(`Cannot read the colour ${value}`)
  }

  // The literal in sRGB, keeping the alpha it was written with
  return { ...toSrgb(literal), alpha: literal.alpha ?? 1 }
}

/**
 * Resolves a colour token by its name.
 *
 * @param theme - The theme declaring it.
 * @param token - The name after `--color-`.
 * @returns The colour in sRGB, with its alpha.
 */
function resolveToken(theme: Theme, token: string): RgbWithAlpha {
  // The token's declared value
  const value = theme.colors.get(token)

  // A name the theme never declares, such as a typo, must fail rather than read as some colour
  if (value === undefined) {
    throw new Error(`The theme declares no colour ${token}`)
  }

  // The value, resolved in turn
  return resolveColorValue(theme, value)
}

/**
 * Reads an opacity step the theme names, such as `tint` after a colour class's slash or `dim` after an element's
 * `opacity-`. The lint keeps a number or an arbitrary value off both, so either one reads as an unknown step.
 *
 * @param theme - The theme declaring the steps.
 * @param modifier - The step's name.
 * @returns The opacity, between 0 and 1.
 */
export function opacityOf(theme: Theme, modifier: string): number {
  // The step's declared value
  const step = theme.opacities.get(modifier)

  // A step the theme never declares
  if (step === undefined) {
    throw new Error(`The theme declares no opacity ${modifier}`)
  }

  // The step's percentage
  return percentageOf(theme, step)
}

/**
 * Reads a percentage, written out or named through `var(--opacity-*)`.
 *
 * @param theme - The theme declaring the named steps.
 * @param value - The CSS value.
 * @returns The fraction, between 0 and 1.
 */
function percentageOf(theme: Theme, value: string): number {
  // A step named through var()
  const reference = OPACITY_REFERENCE.exec(value)?.[1]

  // That step's own value
  if (reference !== undefined) {
    return opacityOf(theme, reference)
  }

  // A written-out percentage
  const percentage = PERCENTAGE.exec(value)?.[1]

  // Neither a step nor a percentage
  if (percentage === undefined) {
    throw new Error(`Cannot read the percentage ${value}`)
  }

  // As a fraction
  return Number(percentage) / 100
}

/**
 * Reads the colours a custom property names through `var()`, such as a gradient's stops or an outline's colour.
 *
 * @param stylesheet - The stylesheet's text.
 * @param property - The custom property, such as `--page-backdrop`.
 * @returns Each colour's value, as written.
 */
export function readPropertyColors(stylesheet: string, property: string): string[] {
  // The property's declaration, up to its semicolon, in the sheet as the browser reads it
  const declaration = new RegExp(`${property}\\s*:([^;]+);`).exec(
    stylesheet.replace(COMMENT, '')
  )?.[1]

  // A missing property must fail rather than leave nothing to check
  if (declaration === undefined) {
    throw new Error(`The stylesheet declares no ${property}`)
  }

  // A colour written out would be passed over, and its gradient would read as one stop fewer
  if (LITERAL_COLOR.test(declaration)) {
    throw new Error(`${property} writes a colour out, and only var(--color-*) tokens are read here`)
  }

  // Each var() colour in it
  const colors = [...declaration.matchAll(/var\(--color-[a-z0-9-]+\)/g)].map((match) => match[0])

  // A property naming no colour leaves nothing to check, which would pass every pairing
  if (colors.length === 0) {
    throw new Error(`${property} names no colour token`)
  }

  // The colours
  return colors
}
