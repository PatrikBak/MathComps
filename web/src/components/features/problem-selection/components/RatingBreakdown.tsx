'use client'

import { useFormatter, useTranslations } from 'next-intl'

import { describeUser } from '@/components/features/profile/model/user-identity'

import { useAspectNames } from '../hooks/use-aspect-names'
import {
  aspectKey,
  averageScore,
  headedAspects,
  type RatingAspect,
  scoreOn,
} from '../model/rating-aspects'
import type { ProposalRating } from '../model/selection-types'
import { DifficultyHeading } from './DifficultyHeading'

/** A score as the selection shows it: always to a tenth, the scale's step, and an average to a hundredth. */
export const SCORE_FORMAT = { minimumFractionDigits: 1, maximumFractionDigits: 2 } as const

/**
 * Props for the {@link RatingBreakdown} component.
 */
type RatingBreakdownProps = {
  /** The problem's ratings, at least one scoring an aspect shown. */
  ratings: readonly ProposalRating[]
  /** The aspects shown, in the order their columns read. */
  aspects: readonly RatingAspect[]
}

/**
 * Who rated a problem and how, as a small table: a row per reviewer who scored any aspect shown, with the score they
 * gave each, then the average of each aspect over the reviewers who scored it. The aspects' columns are named as
 * {@link useAspectNames} names them.
 */
export function RatingBreakdown({ ratings, aspects }: RatingBreakdownProps) {
  // Rating copy
  const t = useTranslations('problemSelection.ratings')

  // Profile copy
  const tProfile = useTranslations('profile')

  // Each aspect's names
  const { namesOf } = useAspectNames(aspects)

  // The aspects headed on their own, and the difficulties headed together
  const { standalone, grouped } = headedAspects(aspects)

  // Whether the header has the difficulties' heading, over a second row heading each of them
  const hasDifficultyHeading = grouped.length > 0

  // How many rows the header takes
  const headerRows = hasDifficultyHeading ? 2 : 1

  // A function which heads an aspect's column, spanning as many of the header's rows as asked
  const headerOf = (aspect: RatingAspect, rowSpan?: number) => (
    <th key={aspectKey(aspect)} rowSpan={rowSpan} className="px-1.5 text-right font-medium">
      {namesOf(aspect).name}
    </th>
  )

  // The ratings scoring an aspect shown
  const shown = ratings.filter((rating) =>
    aspects.some((aspect) => scoreOn(rating, aspect) !== null)
  )

  return (
    <table className="border-collapse text-xs hyphens-none">
      {/* The aspects, the difficulties under their heading where they are grouped */}
      <thead className="align-bottom text-muted">
        {/* The first row, each header but the difficulties' heading spanning the second row where there is one */}
        <tr>
          <th rowSpan={headerRows} className="pr-3 text-left font-medium">
            <span className="sr-only">{t('name')}</span>
          </th>
          {standalone.map((aspect) => headerOf(aspect, headerRows))}
          {hasDifficultyHeading && (
            <DifficultyHeading
              columns={grouped.length}
              className="px-1.5 pb-1 text-center font-medium"
            />
          )}
        </tr>

        {/* The second row, the grouped difficulties' headers */}
        {hasDifficultyHeading && <tr>{grouped.map((aspect) => headerOf(aspect))}</tr>}
      </thead>

      {/* A row per reviewer */}
      <tbody>
        {shown.map((rating) => (
          <tr key={rating.rater.id}>
            <th scope="row" className="pr-3 text-left font-normal">
              {describeUser(rating.rater, tProfile('defaultUser'))}
            </th>
            {aspects.map((aspect) => {
              // The score this reviewer gave the aspect, none where they gave it none
              const score = scoreOn(rating, aspect)

              return (
                <td key={aspectKey(aspect)} className="px-1.5 text-right tabular-nums">
                  {score === null ? <NoScore /> : <Score score={score} />}
                </td>
              )
            })}
          </tr>
        ))}
      </tbody>

      {/* The averages */}
      <tfoot>
        <tr className="border-t border-foreground/10">
          <th scope="row" className="pt-0.5 pr-3 text-left font-medium">
            {t('average')}
          </th>
          {aspects.map((aspect) => {
            // The aspect's average, none while nobody has scored it
            const average = averageScore(shown, aspect)

            return (
              <td
                key={aspectKey(aspect)}
                className="px-1.5 pt-0.5 text-right font-semibold tabular-nums"
              >
                {average === null ? <NoScore /> : <Score score={average} />}
              </td>
            )
          })}
        </tr>
      </tfoot>
    </table>
  )
}

/**
 * Props for the {@link Score} component.
 */
type ScoreProps = {
  /** The score, one reviewer's or an average. */
  score: number
}

/**
 * A score, in the reader's language and rounded for reading.
 */
export function Score({ score }: ScoreProps) {
  // Numbers in the reader's language
  const format = useFormatter()

  // The score, rounded for reading
  return format.number(score, SCORE_FORMAT)
}

/**
 * The mark standing in for a missing number.
 */
export function NoScore() {
  // A faint dash in the score's place
  return <span className="text-muted/50">–</span>
}
