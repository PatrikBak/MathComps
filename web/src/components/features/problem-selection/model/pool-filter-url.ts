import { parseMember } from '@/components/shared/utils/collection-utils'
import type { AddressedValue } from '@/components/shared/utils/url-utils'

import { POOL_STANDINGS, type PoolFilter } from './pool-filter'
import { PROPOSAL_AREAS } from './selection-types'

/** The query parameter carrying the search text. */
const QUERY_PARAM = 'q'

/** The query parameter naming a recommendation target a problem must count toward, by its key, once per target. */
const CATEGORY_PARAM = 'category'

/** The query parameter naming an area a problem must belong to, once per area. */
const AREA_PARAM = 'area'

/** The query parameter showing the set-aside problems in place of the live ones. */
const SET_ASIDE_PARAM = 'setAside'

/** The query parameter naming the State answer. */
const STANDING_PARAM = 'state'

/** Every query parameter the pool's filter owns. */
export const POOL_FILTER_PARAMS = [
  QUERY_PARAM,
  CATEGORY_PARAM,
  AREA_PARAM,
  SET_ASIDE_PARAM,
  STANDING_PARAM,
] as const

/**
 * Writes the pool's filter into query parameters, so a reload comes back to it and the address can be handed to
 * somebody else.
 *
 * @param filter - What the pool is narrowed to.
 *
 * @returns The query string, without its leading question mark; empty when nothing narrows the pool.
 */
export function toPoolFilterQuery(filter: PoolFilter): string {
  // What the address will carry, always written in the same order, so the same filter makes the same address
  const params = new URLSearchParams()

  // The search as typed, once it holds more than spaces
  if (filter.query.trim() !== '') params.set(QUERY_PARAM, filter.query)

  // Each target picked, in the order the facet lists them
  filter.targets.forEach((key) => params.append(CATEGORY_PARAM, key))

  // Each area picked, in the order the facet lists them
  filter.areas.forEach((area) => params.append(AREA_PARAM, area))

  // The set-aside problems, when asked
  if (filter.isShowingSetAside) params.set(SET_ASIDE_PARAM, '1')

  // The State answer, once one is picked
  if (filter.standing !== null) params.set(STANDING_PARAM, filter.standing)

  // The address's query
  return params.toString()
}

/**
 * Reads back what {@link toPoolFilterQuery} wrote. An area or a State answer the facets have no option for is left
 * out rather than trusted, since a query string is somebody's typing. Each target is kept once, as named.
 *
 * @param params - The address's query parameters.
 *
 * @returns What the address narrows the pool to.
 */
export function fromPoolFilterQuery(params: URLSearchParams): PoolFilter {
  // The targets the address names
  const targets = params.getAll(CATEGORY_PARAM)

  // The areas the address names
  const areas = params.getAll(AREA_PARAM)

  // The filter, the areas among their own options in the order the facet lists them, each target once, and the
  // State answer among the facet's own
  return {
    query: params.get(QUERY_PARAM) ?? '',
    targets: [...new Set(targets)],
    areas: PROPOSAL_AREAS.filter((area) => areas.includes(area)),
    isShowingSetAside: params.get(SET_ASIDE_PARAM) === '1',
    standing: parseMember(params.get(STANDING_PARAM), POOL_STANDINGS),
  }
}

/** The pool's filter as the address carries it, in the query parameters the filter owns. */
export const POOL_FILTER_ADDRESS: AddressedValue<PoolFilter> = {
  params: POOL_FILTER_PARAMS,
  read: fromPoolFilterQuery,
  toQuery: toPoolFilterQuery,
}
