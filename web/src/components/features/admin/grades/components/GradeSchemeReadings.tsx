'use client'

import { useTranslations } from 'next-intl'
import { type ReactNode, useState } from 'react'

import { SegmentedSwitch } from '@/components/shared/components/SegmentedSwitch'
import { assertNever } from '@/components/shared/utils/assert-never'

import type { SchemeComparison } from '../model/scheme-comparison'
import { EnglishText } from './EnglishText'
import { GradeSchemeLines } from './GradeSchemeLines'

/**
 * Which of a changed scheme's readings is shown: the one graded by, the one as it reads now, or what differs.
 */
type SchemeView = 'used' | 'latest' | 'changes'

/**
 * Props for the {@link GradeSchemeReadings} component.
 */
type GradeSchemeReadingsProps = {
  /** How the suggestion's scheme stands against the problem's. */
  comparison: SchemeComparison
  /** When the scheme changed, written beside the switch. */
  note: ReactNode
}

/**
 * A scheme's text, with a switch between its readings where it changed since the suggestion.
 */
export function GradeSchemeReadings({ comparison, note }: GradeSchemeReadingsProps) {
  // AI suggestion copy
  const t = useTranslations('admin.grades.proposal')

  // The reading shown, which starts with the scheme graded by
  const [view, setView] = useState<SchemeView>('used')

  // The way the comparison came out
  switch (comparison.kind) {
    // Only one reading to show
    case 'unchanged':
      return <EnglishText content={comparison.scheme.text} />

    // The readings on offer, and the one picked
    case 'changed':
      return (
        <div>
          {/* The switch, beside when the scheme changed */}
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
            <SegmentedSwitch
              value={view}
              onChange={setView}
              ariaLabel={t('schemeView')}
              options={[
                { value: 'used', label: t('schemeUsed') },
                { value: 'latest', label: t('schemeLatest') },
                { value: 'changes', label: t('schemeChanges') },
              ]}
            />

            {note}
          </div>

          {/* The reading */}
          <SchemeReading view={view} comparison={comparison} />
        </div>
      )

    // A comparison nothing here knows
    default:
      return assertNever(comparison)
  }
}

/**
 * Props for the {@link SchemeReading} component.
 */
type SchemeReadingProps = {
  /** The reading shown. */
  view: SchemeView
  /** The two schemes and the lines between them. */
  comparison: Extract<SchemeComparison, { kind: 'changed' }>
}

/**
 * One reading of a changed scheme.
 */
function SchemeReading({ view, comparison }: SchemeReadingProps) {
  // The reading picked
  switch (view) {
    // The scheme graded by
    case 'used':
      return <EnglishText content={comparison.scheme.text} />

    // The scheme as it reads now
    case 'latest':
      return <EnglishText content={comparison.newerScheme.text} />

    // What differs between the two, under its headings
    case 'changes':
      return <GradeSchemeLines lines={comparison.lines} changedOnly />

    // A reading nothing here knows
    default:
      return assertNever(view)
  }
}
