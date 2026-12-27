import { ACTIVE_FILTERS_CONSTANTS } from '../constants/filter-constants'
import type { SearchFiltersState } from '../types/problem-library-types'
import type { CompetitionTree } from './competition-tree'
import { countActiveFilters } from './filter-validation'
import { deserializeFilters } from './search-url-serialization'

/**
 * Creates a default empty search filters state.
 *
 * @returns The filters with nothing filtered on.
 */
export const createDefaultFilters = (): SearchFiltersState => ({
  searchText: '',
  searchInSolution: false,
  seasons: [],
  problemNumbers: [],
  tags: [],
  tagLogic: 'or',
  authors: [],
  authorLogic: 'or',
  competitionSelection: [],
  favoritesOnly: false,
  markStatus: null,
  listContentId: null,
})

/**
 * Result of URL-first filter initialization.
 */
type UrlInitializationResult = {
  /** The filters the library starts out under. */
  filters: SearchFiltersState
  /** Whether the URL named a season that is not a number, so none of it was applied. */
  hasInvalidParams: boolean
  /** Whether the URL carried more filters than the library will apply at once. */
  hasTooManyFilters: boolean
}

/**
 * Reads a URL into the filters the library starts under, without a taxonomy to hand. A URL that is
 * empty, that names a season that is not a number, or that carries more filters than the library will
 * apply at once falls back to the defaults. A key that names no filter is skipped.
 *
 * The competition paths it returns are the ones the URL was written with, still unproven: only
 * {@link namesOnlyKnownCompetitions} can say whether the taxonomy still answers to them, and it needs
 * the taxonomy that arrives with the first answer from the archive.
 *
 * @param searchParams - The URL search parameters
 *
 * @returns The starting filters, and why the URL was refused, if it was
 */
export function initializeFiltersFromUrlOrDefaults(
  searchParams: URLSearchParams
): UrlInitializationResult {
  // Nothing in the URL to read
  if (searchParams.toString().length === 0) {
    // Nothing filtered on, and nothing to answer for
    return {
      filters: createDefaultFilters(),
      hasInvalidParams: false,
      hasTooManyFilters: false,
    }
  }

  // The URL as filters, null when a season in it is not a number
  const parsedFilters = parseAndInterpretFilters(searchParams)

  // A URL naming a season that is not a number
  if (parsedFilters === null) {
    // All of it is dropped rather than half of it applied
    return {
      filters: createDefaultFilters(),
      hasInvalidParams: true,
      hasTooManyFilters: false,
    }
  }

  // More filters than the library is willing to apply at once
  if (countActiveFilters(parsedFilters) > ACTIVE_FILTERS_CONSTANTS.maxFilterLimit) {
    // Dropped wholesale rather than truncated
    return {
      filters: createDefaultFilters(),
      hasInvalidParams: false,
      hasTooManyFilters: true,
    }
  }

  // The filters the URL named, within the limit
  return {
    filters: parsedFilters,
    hasInvalidParams: false,
    hasTooManyFilters: false,
  }
}

/**
 * Reads a URL into the filters it names. A season that is not a number costs the whole URL.
 *
 * @param searchParams - The URL search parameters.
 *
 * @returns The {@link SearchFiltersState} the URL names, or null when a season in it is not a number.
 */
function parseAndInterpretFilters(searchParams: URLSearchParams): SearchFiltersState | null {
  // The filters as the URL names them
  const rawUrlState = deserializeFilters(searchParams.toString())

  // A school year is named by its edition number, so anything else names no season at all
  if (rawUrlState.seasons.some((season) => !/^[0-9]+$/.test(season.slug))) return null

  // The state the URL named, with the paths lifted out of it
  const { competitionPaths, ...finalState } = rawUrlState

  // The filters, each competition standing as the path the URL addressed it by
  return {
    ...finalState,
    competitionSelection: competitionPaths,
  }
}

/**
 * Whether every competition a URL's filters name still answers to a node in the taxonomy, which only
 * arrives once the archive has answered.
 *
 * A path no node answers to costs the whole URL rather than only itself, since a filter honoured in
 * part is worse than one obviously refused. The archive has by then already been asked for those
 * filters, so what a refusal here throws away is the state, not the request spent on it.
 *
 * @param filters - The filters the URL named.
 * @param competitionTree - The taxonomy to hold them against.
 *
 * @returns Whether the taxonomy still knows all of them.
 */
export function namesOnlyKnownCompetitions(
  filters: SearchFiltersState,
  competitionTree: CompetitionTree
): boolean {
  // Every competition named has to still be there, since the URL was written against an older taxonomy
  return filters.competitionSelection.every((selection) => competitionTree.byPath.has(selection))
}
