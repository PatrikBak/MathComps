import { describe, expect, it } from 'vitest'

import { isDecimal, roundTo } from '../number-utils'

describe('roundTo', () => {
  it('scales to the given decimals and rounds to nearest', () => {
    // A long decimal below the halfway point rounds down
    expect(roundTo(12.3412, 2)).toBe(12.34)
    // A long decimal above the halfway point rounds up
    expect(roundTo(12.3456, 2)).toBe(12.35)
  })
})

describe('isDecimal', () => {
  it('takes a number written plainly, as a number or as text', () => {
    // A whole number, a fraction, the same as text, a point at either end, either sign, an exponent either way,
    // and a number large enough to write itself with one
    const values = [3, 2.5, '2.5', '.5', '5.', '-4', '+4', '1e3', '1.5E-2', 1e21]

    // Every one a decimal
    expect(values.filter((value) => !isDecimal(value))).toEqual([])
  })

  it('refuses anything but a number written plainly', () => {
    // Text that is no number, a padded number, hex, a decimal comma, the non-numbers, and values of other kinds
    const values = [
      '',
      'abc',
      ' 2',
      '2 ',
      '0x10',
      '1,5',
      'Infinity',
      'NaN',
      NaN,
      Infinity,
      null,
      true,
      [3],
    ]

    // None a decimal
    expect(values.filter((value) => isDecimal(value))).toEqual([])
  })

  it('takes a number up to the largest a decimal holds, and refuses one past it', () => {
    // Just below the largest decimal, and past it, either side of zero
    const values = ['7.9e28', -7.9e28, '8e28', -8e28]

    // The first two only
    expect(values.map((value) => isDecimal(value))).toEqual([true, true, false, false])
  })
})
