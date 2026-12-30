/** The length custom properties of globals.css that script reads. */
export const CSS_LENGTH_VARIABLES = ['--header-height', '--scroll-offset-for-script'] as const

/** A length custom property of globals.css that script reads. */
export type CssLengthVariable = (typeof CSS_LENGTH_VARIABLES)[number]
