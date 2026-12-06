import type { SearchableSelectOption } from '@/components/shared/components/select/SearchableSelect'

/** The page's route, without its locale. */
export const HARNESS_ROUTE = '/dev/select'

/** The choices every dropdown on the page offers, some spelled with diacritics. */
export const HARNESS_OPTIONS: readonly SearchableSelectOption[] = [
  { value: 'bratislava', label: 'Bratislava' },
  { value: 'kosice', label: 'Košice' },
  { value: 'zilina', label: 'Žilina' },
]

/** The page's own words, which read the same in every locale. */
export const HARNESS_COPY = {
  /** What a dropdown shows before anything is picked. */
  placeholder: 'Pick a city',
  /** The name of the searchable dropdown's input. */
  searchLabel: 'Search a city',
  /** What the searchable dropdown shows when nothing matches. */
  noMatch: 'No city matches',
}
