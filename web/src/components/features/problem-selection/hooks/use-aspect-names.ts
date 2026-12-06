'use client'

import { useTranslations } from 'next-intl'

import { assertNever } from '@/components/shared/utils/assert-never'

import { headedAspects, type RatingAspect } from '../model/rating-aspects'
import { useSelectionCategoryName } from './use-selection-category-name'

/**
 * The names an aspect goes by in a view of some aspects.
 */
export type AspectNames = {
  /** What its row or column is headed. */
  name: string
  /** What its column is headed where a phone leaves little room. */
  shortName: string
  /** What it is called standing on its own, without the heading over a view's difficulties. */
  fullName: string
}

/**
 * Return type for {@link useAspectNames}.
 */
type UseAspectNamesResult = {
  /** The names an aspect of the view goes by. */
  namesOf: (aspect: RatingAspect) => AspectNames
}

/**
 * The names the aspects of one view go by. A view showing one difficulty calls it the difficulty, and one showing
 * several heads them together and names each by its category, as {@link useSelectionCategoryName} names it.
 *
 * @param aspects - The aspects the view shows.
 *
 * @returns Each aspect's names.
 */
export function useAspectNames(aspects: readonly RatingAspect[]): UseAspectNamesResult {
  // Rating copy
  const t = useTranslations('problemSelection.ratings')

  // A function which names a category
  const categoryName = useSelectionCategoryName()

  // Whether the view heads its difficulties together, each named by its category
  const isDifficultyGrouped = headedAspects(aspects).grouped.length > 0

  // A function which gives an aspect's names in the view
  const namesOf = (aspect: RatingAspect): AspectNames => {
    // By the kind of aspect
    switch (aspect.kind) {
      // The beauty, by its own names
      case 'beauty':
        return { name: t('beauty'), shortName: t('beautyShort'), fullName: t('beauty') }

      // A difficulty, named by its category among others, else plainly the difficulty
      case 'difficulty': {
        // The difficulty's own name, where it stands alone
        const plain = {
          name: t('difficulty'),
          shortName: t('difficultyShort'),
          fullName: t('difficulty'),
        }

        // Named plainly where it stands alone or names no category
        if (!isDifficultyGrouped || aspect.category === null) return plain

        // The category's name
        const category = categoryName(aspect.category)

        // Named by its category, and in full with the difficulty
        return { name: category, shortName: category, fullName: t('difficultyOf', { category }) }
      }

      // Every kind is handled above
      default:
        return assertNever(aspect)
    }
  }

  // The names
  return { namesOf }
}
