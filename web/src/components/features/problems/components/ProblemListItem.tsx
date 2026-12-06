'use client'

import { memo } from 'react'

import { ProblemCard, type ProblemCardProps } from './ProblemCard'
import { ProblemCardSlot } from './ProblemCardLayout'

/**
 * A problem's card as one row of the list, spaced from the row below it.
 */
export const ProblemListItem = memo(function ProblemListItem(cardProps: ProblemCardProps) {
  return (
    <ProblemCardSlot view={cardProps.view} className="pr-2">
      <ProblemCard {...cardProps} />
    </ProblemCardSlot>
  )
})
