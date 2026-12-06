'use client'

import { useMounted } from '@mantine/hooks'
import { useState } from 'react'

import { SearchableSelect } from '@/components/shared/components/select/SearchableSelect'
import { Select } from '@/components/shared/components/select/Select'

import { HARNESS_COPY, HARNESS_OPTIONS } from './select-harness'

/**
 * Dev-only harness for the house dropdowns on their own: a {@link Select} above a {@link SearchableSelect}, both
 * offering the same choices.
 */
export default function SelectPage() {
  // The plain dropdown's pick
  const [pickedValue, setPickedValue] = useState('')

  // The searchable dropdown's pick
  const [searchedValue, setSearchedValue] = useState('')

  // Whether the page has mounted in the browser
  const isMounted = useMounted()

  // Nothing until then, so the dropdowns only show once pressing them can open them
  if (!isMounted) return null

  // Both dropdowns, one above the other
  return (
    <div className="mx-auto max-w-md space-y-8 px-4 py-8">
      <Select
        options={HARNESS_OPTIONS}
        value={pickedValue}
        onChange={setPickedValue}
        placeholder={HARNESS_COPY.placeholder}
      />
      <SearchableSelect
        options={HARNESS_OPTIONS}
        value={searchedValue}
        onChange={setSearchedValue}
        placeholder={HARNESS_COPY.placeholder}
        emptyMessage={HARNESS_COPY.noMatch}
        ariaLabel={HARNESS_COPY.searchLabel}
      />
    </div>
  )
}
