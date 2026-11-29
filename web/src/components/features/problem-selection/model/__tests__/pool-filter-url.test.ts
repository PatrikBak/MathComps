import { describe, expect, it } from 'vitest'

import { OPEN_POOL_FILTER, type PoolFilter } from '../pool-filter'
import { fromPoolFilterQuery, POOL_FILTER_PARAMS, toPoolFilterQuery } from '../pool-filter-url'

/** A pool narrowed every way the address can say, for the round trip to carry. */
const FULLY_NARROWED: PoolFilter = {
  query: 'triangle ',
  targets: ['elementary', 'advanced'],
  areas: ['geometry', 'numberTheory'],
  isShowingSetAside: true,
  standing: 'notSelected',
}

/**
 * Reads a query string the way the pool does.
 *
 * @param query - The query string, without its leading question mark.
 *
 * @returns What the address narrows the pool to.
 */
function read(query: string): PoolFilter {
  // What the pool would show on landing there
  return fromPoolFilterQuery(new URLSearchParams(query))
}

describe('toPoolFilterQuery', () => {
  it('carries nothing when nothing narrows the pool', () => {
    // The pool narrowed by nothing, written into the address
    const query = toPoolFilterQuery(OPEN_POOL_FILTER)

    // A bare address, carrying no query of the pool's at all
    expect(query).toBe('')
  })

  it('writes only the parameters the filter owns', () => {
    // The parameters a fully narrowed filter writes
    const written = [...new URLSearchParams(toPoolFilterQuery(FULLY_NARROWED)).keys()]

    // Each one owned, or every write of the filter would leave the last one's value standing beside its own
    expect(
      written.filter((param) => !(POOL_FILTER_PARAMS as readonly string[]).includes(param))
    ).toEqual([])
  })
})

describe('fromPoolFilterQuery', () => {
  it('reads back everything it wrote', () => {
    // Round-tripped through the address, the search's trailing space included
    expect(read(toPoolFilterQuery(FULLY_NARROWED))).toEqual(FULLY_NARROWED)
  })

  it('keeps only the areas and the State answers the facets have, and each category once as the address names it', () => {
    // Read off an address naming categories out of order and twice, and an area and a State answer the facets have
    // no option for
    const filter = read(
      'category=advanced&category=bogus&category=elementary&category=advanced&area=nope&state=nope'
    )

    // Every category once, the selection's own categories not known yet, no area and no State answer
    expect(filter.targets).toEqual(['advanced', 'bogus', 'elementary'])
    expect(filter.areas).toEqual([])
    expect(filter.standing).toBeNull()
  })
})
