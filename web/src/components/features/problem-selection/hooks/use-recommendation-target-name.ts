'use client'

import { useCallback } from 'react'

import { assertNever } from '@/components/shared/utils/assert-never'

import type { RecommendationTarget } from '../model/recommendation-targets'
import { useSelectionCategoryName } from './use-selection-category-name'

/**
 * What each recommendation target is called in the reader's language: a category as {@link useSelectionCategoryName}
 * names it, and a paper by its own name.
 *
 * @returns A function which names a target.
 */
export function useRecommendationTargetName(): (target: RecommendationTarget) => string {
  // A function which names a category
  const categoryName = useSelectionCategoryName()

  // A function which names a target
  return useCallback(
    (target: RecommendationTarget) => {
      // By the kind of target
      switch (target.kind) {
        // A category as the selection names it, a paper by its own name
        case 'category':
          return categoryName(target.category)
        case 'paper':
          return target.paper.name

        // Every kind is handled above
        default:
          return assertNever(target)
      }
    },
    [categoryName]
  )
}
