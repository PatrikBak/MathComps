'use client'

import { useCallback } from 'react'

import { useCategoryName } from '@/components/domain/hosted-competition-category/use-category-name'

import type { SelectionCategory } from '../model/selection-types'

/**
 * What each of the selection's categories is called in the reader's language: one that is a hosted level by the
 * level's own name, any other by the name its organization gives it.
 *
 * @returns A function which names a category.
 */
export function useSelectionCategoryName(): (category: SelectionCategory) => string {
  // What each hosted level is called
  const levelName = useCategoryName()

  // A function which names a category: the level's name, else the category's own
  return useCallback(
    ({ name, hostedCategory }: SelectionCategory) =>
      hostedCategory === null ? name : levelName(hostedCategory),
    [levelName]
  )
}
