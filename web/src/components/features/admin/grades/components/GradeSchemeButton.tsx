'use client'

import { useDisclosure } from '@mantine/hooks'
import { useFormatter, useTranslations } from 'next-intl'

import { Button } from '@/components/shared/components/Button'
import { Modal } from '@/components/shared/components/Modal'
import { assertNever } from '@/components/shared/utils/assert-never'
import { cn } from '@/components/shared/utils/css-utils'

import type { GradeScheme, NewerGradeScheme, SchemeChange } from '../model/grade-proposal-types'
import { compareSchemes, newSchemeChange, type SchemeComparison } from '../model/scheme-comparison'
import { GradeSchemeReadings } from './GradeSchemeReadings'

/**
 * Props for the {@link GradeSchemeButton} component.
 */
type GradeSchemeButtonProps = {
  /** The marking scheme the suggestion was made by. */
  scheme: GradeScheme
  /** The problem's later scheme; null where there is none. */
  newerScheme: NewerGradeScheme | null
  /** Takes a change still new to the grader, as they open it. */
  onNewSchemeSeen: (change: SchemeChange) => void
}

/**
 * The marking scheme behind a suggestion: a button opening it in a window of its own, with when it last changed
 * beside it.
 */
export function GradeSchemeButton({
  scheme,
  newerScheme,
  onNewSchemeSeen,
}: GradeSchemeButtonProps) {
  // AI suggestion copy
  const t = useTranslations('admin.grades.proposal')

  // Whether the scheme changed since the suggestion, and how
  const comparison = compareSchemes(scheme, newerScheme)

  // The change the grader has yet to open; null where there is none
  const unseenChange = newSchemeChange(comparison)

  // Whether the window with the scheme is open
  const [isOpen, { open, close }] = useDisclosure(false)

  // Opens the window, which counts the change as seen
  const openScheme = () => {
    // Opening a change still new counts it as seen
    if (unseenChange !== null) onNewSchemeSeen(unseenChange)

    // Show the scheme
    open()
  }

  return (
    <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
      {/* The button */}
      <Button variant="outline" size="xs" onClick={openScheme}>
        {t('scheme')}
      </Button>

      {/* When the scheme last changed */}
      <SchemeNote comparison={comparison} isHighlighted={unseenChange !== null} />

      {/* The scheme's window */}
      <Modal
        isOpen={isOpen}
        onClose={close}
        title={t('scheme')}
        showCloseButton
        // The readings differ in height, so the window hangs from the top, where its edge stays put
        align="top"
        className="sm:max-w-3xl"
      >
        <GradeSchemeReadings
          comparison={comparison}
          note={<SchemeNote comparison={comparison} isHighlighted={false} />}
        />
      </Modal>
    </div>
  )
}

/**
 * Props for the {@link SchemeNote} component.
 */
type SchemeNoteProps = {
  /** How the suggestion's scheme stands against the problem's. */
  comparison: SchemeComparison
  /** Whether the date is set to catch the eye. */
  isHighlighted: boolean
}

/**
 * When the scheme last changed, and whether that was after the suggestion.
 */
function SchemeNote({ comparison, isHighlighted }: SchemeNoteProps) {
  // AI suggestion copy
  const t = useTranslations('admin.grades.proposal')

  // Dates in the reader's language
  const format = useFormatter()

  // A function which writes a scheme's date down to the minute
  const formatDate = (instant: string) =>
    format.dateTime(new Date(instant), { dateStyle: 'short', timeStyle: 'short' })

  // The note's colour, the plain one unless it is to catch the eye
  const className = cn('text-xs tabular-nums', isHighlighted ? 'text-warning-light' : 'text-muted')

  // The way the comparison came out
  switch (comparison.kind) {
    // Still the suggestion's own scheme
    case 'unchanged':
      return (
        <span className={className}>
          {t('schemeUpdated', { date: formatDate(comparison.scheme.since) })}
        </span>
      )

    // Changed since
    case 'changed':
      return (
        <span className={className}>
          {t('schemeChanged', { date: formatDate(comparison.newerScheme.since) })}
        </span>
      )

    // A comparison nothing here knows
    default:
      return assertNever(comparison)
  }
}
