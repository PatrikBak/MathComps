/**
 * Rounds a number to a given number of decimal places.
 *
 * @param value - The number to round.
 * @param decimals - How many decimal places to keep.
 *
 * @returns The value rounded to `decimals` places.
 */
export function roundTo(value: number, decimals: number): number {
  // Scale by 10^decimals, round to an integer, and scale back (toFixed would give a string)
  const factor = 10 ** decimals
  return Math.round(value * factor) / factor
}

/**
 * Whether a value is a number the backend can bind as a decimal: one written plainly, in a number or a string, that
 * fits in a decimal.
 *
 * @param value - The value.
 *
 * @returns True for a number written plainly that a decimal holds.
 */
export function isDecimal(value: unknown): value is number | string {
  // A number as written that the backend binds as a decimal: an optional sign, digits with a point anywhere among
  // them, and an optional exponent
  const decimalNumber = /^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$/

  // The largest number a decimal holds, either side of zero
  const largestDecimalSize = 79228162514264337593543950335

  // The value as text: a number written out, anything else as sent
  const text = typeof value === 'number' ? String(value) : value

  // A number written plainly, no larger than a decimal holds
  return (
    typeof text === 'string' &&
    decimalNumber.test(text) &&
    Math.abs(Number(text)) <= largestDecimalSize
  )
}
