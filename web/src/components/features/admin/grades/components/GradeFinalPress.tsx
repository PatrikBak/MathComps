'use client'

import { useDisclosure } from '@mantine/hooks'
import { Check } from 'lucide-react'
import { useFormatter, useTranslations } from 'next-intl'
import { useRef } from 'react'

import { Button } from '@/components/shared/components/Button'
import { ConfirmDialog } from '@/components/shared/components/ConfirmDialog'
import { focusForReader } from '@/components/shared/utils/focus-utils'
import { useHasPassed } from '@/hooks/use-has-passed'

/**
 * Props for the {@link GradeFinalPress} component.
 */
type GradeFinalPressProps = {
  /** Whether the grade is final, which it then stays. */
  isFinal: boolean
  /** Whether the grade carries a mark. */
  hasMark: boolean
  /** When the student can no longer comment on their own solutions, as an ISO-8601 string. */
  notesCloseAt: string
  /** Makes the grade final. */
  onMakeFinal: () => void
}

/**
 * Whether a grade is final, and the press that makes it so. Final is one-way, so the press asks first, and it opens
 * only once there is a mark and the student can no longer comment.
 */
export function GradeFinalPress({
  isFinal,
  hasMark,
  notesCloseAt,
  onMakeFinal,
}: GradeFinalPressProps) {
  // Grade panel copy
  const t = useTranslations('admin.grades.panel')

  // Dates in the reader's language
  const format = useFormatter()

  // Whether the student's notes have closed
  const haveNotesClosed = useHasPassed(notesCloseAt)

  // Whether the question before making the grade final is up
  const [isAsking, { open: ask, close: dismiss }] = useDisclosure(false)

  // The place the press stands in
  const placeRef = useRef<HTMLDivElement>(null)

  // A function which makes the grade final once the grader has confirmed it
  const makeFinal = () => {
    // The grade made final
    onMakeFinal()

    // Focus on the press's place, since the press is gone by the time the question hands focus back
    requestAnimationFrame(() => focusForReader(placeRef.current, { preventScroll: true }))
  }

  return (
    <div
      ref={placeRef}
      tabIndex={-1}
      className="flex flex-col items-start gap-1.5 focus:outline-hidden"
    >
      {/* Whether the grade is final, or the press making it so */}
      {isFinal ? (
        // A final grade, which says so and offers nothing
        <p className="flex items-center gap-1.5 text-sm font-semibold text-success-light">
          <Check size={16} strokeWidth={3} aria-hidden />
          {t('final')}
        </p>
      ) : (
        // The press, and when it opens while the student can still comment
        <>
          <Button
            size="sm"
            variant="secondary"
            disabled={!hasMark || !haveNotesClosed}
            onClick={ask}
          >
            {t('makeFinal')}
          </Button>
          {!haveNotesClosed && (
            <p className="text-xs text-muted">
              {t('finalOpensAt', {
                time: format.dateTime(new Date(notesCloseAt), {
                  dateStyle: 'short',
                  timeStyle: 'short',
                }),
              })}
            </p>
          )}
        </>
      )}

      {/* The question before the grade goes final, kept mounted so it finishes closing once the grade turns final */}
      <ConfirmDialog
        isOpen={isAsking}
        onClose={dismiss}
        onConfirm={makeFinal}
        title={t('finalConfirmTitle')}
        message={t('finalConfirmMessage')}
        confirmText={t('makeFinal')}
        variant="default"
      />
    </div>
  )
}
