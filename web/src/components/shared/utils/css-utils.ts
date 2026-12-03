import { type ClassValue, clsx } from 'clsx'
import { twMerge } from 'tailwind-merge'

/**
 * Utility function for merging Tailwind CSS classes with clsx and twMerge.
 * Handles conditional classes and removes duplicates.
 * @param inputs - Class values to merge
 * @returns Merged and deduplicated class string
 */
export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs))
}

/**
 * Writes a value as a quoted CSS string, which CSS reads back as exactly that value, whatever characters it holds.
 * Follows the CSSOM's "serialize a string".
 *
 * @param value - The value.
 * @returns The value as a quoted CSS string.
 */
export function cssString(value: string): string {
  // Each character of the value in the form a CSS string carries it
  const body = [...value].map(cssStringCharacter).join('')

  // The escaped characters between double quotes
  return `"${body}"`
}

/**
 * One character in the form a CSS string carries it.
 *
 * @param character - The character, a whole code point.
 * @returns The character, escaped where a CSS string needs it escaped.
 */
function cssStringCharacter(character: string): string {
  // The code of a NULL
  const NULL_CODE = 0

  // The code of the last control character before the space
  const LAST_LOW_CONTROL_CODE = 0x1f

  // The code of the delete character, a control character standing apart from the rest
  const DELETE_CODE = 0x7f

  // The Unicode replacement character
  const REPLACEMENT_CHARACTER = String.fromCodePoint(0xfffd)

  // The character's code, which tells the control characters apart
  const code = character.charCodeAt(0)

  // A NULL, which a CSS parser reads as the replacement character anyway
  if (code === NULL_CODE) return REPLACEMENT_CHARACTER

  // A control character, as its code in hex behind a backslash, with the space ending the escape
  if (code <= LAST_LOW_CONTROL_CODE || code === DELETE_CODE) return `\\${code.toString(16)} `

  // The string's own quote and escape character, each behind a backslash
  if (character === '"' || character === '\\') return `\\${character}`

  // Any other character as it is
  return character
}
