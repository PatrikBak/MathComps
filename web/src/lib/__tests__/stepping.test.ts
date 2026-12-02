import { describe, expect, it } from 'vitest'

import { describePosition, stepTarget } from '../stepping'

/** A list of four items, in the order it shows them. */
const LIST = ['a', 'b', 'c', 'd']

describe('stepTarget', () => {
  it('enters the list at its first item', () => {
    // Nothing open counts as sitting before the list, so forward lands on the first
    expect(stepTarget(LIST, null, 1)).toBe('a')
  })

  it('moves one place along', () => {
    // Onto the neighbour on whichever side was asked for
    expect(stepTarget(LIST, 'b', 1)).toBe('c')
    expect(stepTarget(LIST, 'b', -1)).toBe('a')
  })

  it('names nowhere to go at either end of the list', () => {
    // Neither before the first item nor past the last is a place in the list
    expect(stepTarget(LIST, 'a', -1)).toBeNull()
    expect(stepTarget(LIST, 'd', 1)).toBeNull()
  })

  it('offers no way backwards out of a list nobody has entered', () => {
    // There is nothing behind the first item to land on
    expect(stepTarget(LIST, null, -1)).toBeNull()
  })

  it('names nowhere to go from an item outside the list, either way', () => {
    // There is no place in the list for the move to start from
    expect(stepTarget(LIST, 'elsewhere', 1)).toBeNull()
    expect(stepTarget(LIST, 'elsewhere', -1)).toBeNull()
  })

  it('passes over skipped items either way', () => {
    // The two in the middle are passed over
    const isSkipped = (id: string) => id === 'b' || id === 'c'

    // So the ends are each other's neighbours
    expect(stepTarget(LIST, 'a', 1, isSkipped)).toBe('d')
    expect(stepTarget(LIST, 'd', -1, isSkipped)).toBe('a')
  })

  it('names nowhere to go once everything ahead is skipped', () => {
    // Everything past the first item is passed over
    const isSkipped = (id: string) => id !== 'a'

    // Nothing ahead to land on
    expect(stepTarget(LIST, 'a', 1, isSkipped)).toBeNull()
  })

  it('enters the list at its first item not skipped', () => {
    // The first item is passed over
    const isSkipped = (id: string) => id === 'a'

    // Nothing open, so forward lands on the second
    expect(stepTarget(LIST, null, 1, isSkipped)).toBe('b')
  })

  it('steps off a skipped item that is open', () => {
    // The open item is one the walk passes over
    const isSkipped = (id: string) => id === 'b'

    // It still has neighbours to move to
    expect(stepTarget(LIST, 'b', 1, isSkipped)).toBe('c')
    expect(stepTarget(LIST, 'b', -1, isSkipped)).toBe('a')
  })
})

describe('describePosition', () => {
  it('counts the place the way the reader reads it', () => {
    // Third of four, rather than the index it sits at
    expect(describePosition(LIST, 'c')).toEqual({ index: 3, total: 4 })
  })

  it('reports no place while nothing is open', () => {
    // Nothing open has no place to count
    expect(describePosition(LIST, null)).toBeNull()
  })

  it('reports no place for an item the list does not hold', () => {
    // An item outside the list has no place in it to count
    expect(describePosition(LIST, 'elsewhere')).toBeNull()
  })
})
