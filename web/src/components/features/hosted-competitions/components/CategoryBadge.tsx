'use client'

import {
  HOSTED_COMPETITION_CATEGORIES,
  type HostedCompetitionCategory,
} from '@/components/domain/hosted-competition-category/hosted-competition-category'
import { useCategoryName } from '@/components/domain/hosted-competition-category/use-category-name'
import { HueBadge } from '@/components/shared/components/HueBadge'

/**
 * Props for the {@link CategoryBadge} component.
 */
type CategoryBadgeProps = {
  /** The level being named. */
  category: HostedCompetitionCategory
}

/**
 * One level, named and coloured by its place among the levels.
 */
export function CategoryBadge({ category }: CategoryBadgeProps) {
  // What the level is called
  const categoryName = useCategoryName()

  return (
    <HueBadge
      label={categoryName(category)}
      hue={HOSTED_COMPETITION_CATEGORIES.indexOf(category)}
    />
  )
}
