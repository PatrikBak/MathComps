'use client'

import { useTranslations } from 'next-intl'

/**
 * Props for the {@link DifficultyHeading} component.
 */
type DifficultyHeadingProps = {
  /** How many columns the difficulties take. */
  columns: number
  /** Classes on the heading's cell. */
  className: string
}

/**
 * The header cell naming the difficulty once over a table's difficulty columns, with a rule beneath the name running
 * over every one of them.
 */
export function DifficultyHeading({ columns, className }: DifficultyHeadingProps) {
  // Rating copy
  const t = useTranslations('problemSelection.ratings')

  return (
    <th scope="colgroup" colSpan={columns} className={className}>
      {/* The name, over the rule */}
      <span className="block border-b border-hairline-strong pb-1">{t('difficulty')}</span>
    </th>
  )
}
