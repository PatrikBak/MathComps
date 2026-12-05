import { ChevronRight } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { cn } from '@/components/shared/utils/css-utils'

import type { ProblemSource } from '../types/problem-api-types'
import { problemSourceCrumbs } from '../utils/problem-source-name'

/**
 * The props of {@link ProblemSourceTrail}.
 */
type ProblemSourceTrailProps = {
  /** Where the problem comes from. */
  source: ProblemSource
}

/**
 * A problem's name as a trail of crumbs in spaced capitals: the school year, the competition's levels outermost
 * first, then the problem's number. A trail too long for its line breaks after a crumb's chevron, so a broken line
 * ends on the chevron pointing to the next.
 */
export function ProblemSourceTrail({ source }: ProblemSourceTrailProps) {
  // Problems library translations
  const tProblems = useTranslations('problems')

  // The crumbs naming the problem
  const { leading, number } = problemSourceCrumbs(source)

  // The chevron closing every crumb before the number
  const chevron = (
    <ChevronRight className="mx-0.5 h-3 w-3 shrink-0 self-center text-muted/60 sm:mx-1.5 sm:h-3.5 sm:w-3.5" />
  )

  return (
    <span
      className={cn(
        'flex flex-wrap items-baseline font-semibold uppercase tabular-nums',
        // Smaller and tighter on a phone
        'text-xs leading-5 tracking-[0.05em] sm:text-sm sm:leading-6 sm:tracking-[0.08em]',
        // Punctuation raised to sit with the capitals
        "[font-feature-settings:'case']"
      )}
    >
      {/* The school year and the competition's levels */}
      {leading.map((crumb) => (
        <span key={crumb} className="inline-flex items-baseline whitespace-nowrap">
          {crumb}
          {chevron}
        </span>
      ))}

      {/* The problem's number, named for a screen reader */}
      <span className="whitespace-nowrap">
        <span className="sr-only">{`${tProblems('problemNumberLabel')} `}</span>
        {number}
      </span>
    </span>
  )
}
