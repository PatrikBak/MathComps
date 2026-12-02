import { Check } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { StudentDetails } from '@/components/features/hosted-competitions/components/StudentDetails'
import { formatScore } from '@/components/features/hosted-competitions/model/hosted-competition-score'
import { SortHeader } from '@/components/shared/components/SortHeader'
import { TruncatedText } from '@/components/shared/components/TruncatedText'
import type { TableSort } from '@/components/shared/utils/table-sort'
import { OPEN_ID_ATTRIBUTE } from '@/hooks/use-focus-return'

import { pairKey } from '../../grades/model/grade-types'
import type { ColumnToFinalize } from '../hooks/use-column-finalizing'
import type { EntrantRun } from '../model/entrant-run'
import {
  type BoardRow,
  columnFinality,
  rankOf,
  type SortBy,
  STARTS_ASCENDING,
} from '../model/grading-board'
import type { GradeSummary, GradingCompetition } from '../model/grading-types'
import { FinalizeCell } from './FinalizeCell'
import { GradeCell } from './GradeCell'
import { RunMarker } from './RunMarker'

/**
 * Props for the {@link GradingGrid} component.
 */
type GradingGridProps = {
  /** The competition. */
  competition: GradingCompetition
  /** The rows as they show, each where it stood when their order was last set. */
  rows: BoardRow[]
  /** Every row of the competition, shown yet or not, which the places are counted among. */
  standings: BoardRow[]
  /** The competition's grades, by pair. */
  grades: ReadonlyMap<string, GradeSummary>
  /** Where each of the competition's entrants stands on their own run, by user. */
  runs: ReadonlyMap<string, EntrantRun>
  /** Opens a pair, by its key. */
  onOpen: (key: string) => void
  /** Asks to make a problem's column final. */
  onFinalize: (column: ColumnToFinalize) => void
  /** How the rows are ordered. */
  sort: TableSort<SortBy>
  /** Orders the rows as asked. */
  onSort: (sort: TableSort<SortBy>) => void
}

/**
 * Students down the side, problems across the top, a total at the end, and a row under them for making a whole
 * problem's column final.
 */
export function GradingGrid({
  competition,
  rows,
  standings,
  grades,
  runs,
  sort,
  onSort,
  onOpen,
  onFinalize,
}: GradingGridProps) {
  // Grading copy
  const t = useTranslations('admin.grading.grid')

  // Copy for where a student is from and in school
  const tDetails = useTranslations('competitions.studentDetails')

  // The table, one row per student and a cell per problem
  return (
    <div className="-mx-4 mt-3 overflow-x-auto bg-surface/30 sm:mx-0 sm:rounded-lg">
      <table className="w-full border-collapse text-xs hyphens-none sm:text-sm">
        <thead>
          <tr className="text-left text-[10px] uppercase tracking-wide text-muted sm:text-xs">
            <SortHeader
              label="#"
              by="rank"
              sort={sort}
              startsAscending={STARTS_ASCENDING}
              onSort={onSort}
              className="w-px whitespace-nowrap py-2 pl-5 pr-1 text-right font-medium sm:pl-6"
              ariaLabel={t('rank')}
              arrowBefore
            />
            <SortHeader
              label={t('student')}
              by="name"
              sort={sort}
              startsAscending={STARTS_ASCENDING}
              onSort={onSort}
              className="w-full whitespace-nowrap py-2 pl-2 pr-2 font-medium sm:px-3"
            />
            <th className="w-px p-0 sm:py-2 sm:pr-3">
              <span className="sr-only">{tDetails('label')}</span>
            </th>
            {competition.problems.map((problem) => (
              <th key={problem.id} className="w-px px-0.5 py-2 text-center font-medium sm:px-2">
                {t('problem', { number: problem.number })}
              </th>
            ))}
            <SortHeader
              label={
                <abbr title={t('total')} className="no-underline">
                  Σ
                </abbr>
              }
              by="total"
              sort={sort}
              startsAscending={STARTS_ASCENDING}
              onSort={onSort}
              className="w-px whitespace-nowrap py-2 pl-2 pr-5 text-center text-sm font-medium normal-case sm:pl-3 sm:pr-6"
              ariaLabel={t('total')}
              buttonClassName="normal-case"
            />
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => {
            // Where the student stands on their own run
            const run = runs.get(row.user.id)

            // The student's row
            return (
              <tr key={row.user.id} className="border-t border-foreground/5">
                {/* Where they stand */}
                <td className="w-px whitespace-nowrap py-0.5 pl-5 pr-1 text-right tabular-nums text-muted sm:pl-6 sm:py-1.5">
                  {rankOf(standings, row) ?? <span className="text-muted/50">–</span>}
                </td>

                {/* Who, whether they may still write, and where they are from and in school on a phone */}
                <th
                  scope="row"
                  className="w-full max-w-0 py-0.5 pl-2 pr-2 text-left font-medium text-foreground sm:px-3 sm:py-1.5"
                >
                  <div className="flex items-center gap-2">
                    <div className="min-w-0">
                      <TruncatedText>{row.name}</TruncatedText>
                    </div>
                    {run !== undefined && <RunMarker run={run} />}
                  </div>
                  <div className="sm:hidden">
                    <StudentDetails student={row} />
                  </div>
                </th>

                {/* Where they are from and in school on a wide screen, a column of no width on a phone so the
                    footer spans the same columns at every width */}
                <td className="w-px whitespace-nowrap p-0 sm:py-1.5 sm:pr-3">
                  <div className="hidden sm:block">
                    <StudentDetails student={row} />
                  </div>
                </td>

                {/* Each problem */}
                {competition.problems.map((problem) => {
                  // The student's pair on this problem
                  const key = pairKey(row.user.id, problem.id)

                  // The student's summary on this problem, where the board holds one
                  const summary = grades.get(key)

                  // The student's cell on this problem
                  return (
                    <td key={problem.id} className="w-px px-0.5 py-0.5 text-center sm:px-1 sm:py-1">
                      <GradeCell
                        pairId={key}
                        conversationCount={summary?.conversationCount ?? 0}
                        grade={summary?.grade ?? null}
                        claim={summary?.claim ?? null}
                        onOpen={onOpen}
                      />
                    </td>
                  )
                })}

                {/* The sum */}
                <td className="w-px whitespace-nowrap py-0.5 pl-2 pr-5 text-center tabular-nums sm:py-1.5 sm:pl-3 sm:pr-6">
                  {/* The number sits centred under Σ, and the final check hangs off it without moving it */}
                  <span className="relative inline-block">
                    {row.total === null ? (
                      <span className="text-muted/50">–</span>
                    ) : (
                      <span
                        className={
                          row.isFinal ? 'font-semibold text-foreground' : 'text-muted-foreground'
                        }
                      >
                        {formatScore(row.total)}
                      </span>
                    )}
                    {row.isFinal && (
                      <Check
                        size={12}
                        strokeWidth={3}
                        className="absolute left-full top-1/2 ml-0.5 -translate-y-1/2 text-success"
                        aria-label={t('final')}
                      />
                    )}
                  </span>
                </td>
              </tr>
            )
          })}
        </tbody>
        <tfoot>
          <tr className="border-t border-foreground/10">
            {/* What the row does, over the place, the name and the student's country and school year */}
            <td
              colSpan={3}
              className="py-1 pl-4 pr-2 text-right text-[10px] font-medium uppercase tracking-wide text-muted sm:py-2 sm:px-3 sm:text-xs"
            >
              {t('makeFinal')}
            </td>

            {/* Each problem's column, named so focus can come back to it once it is made final */}
            {competition.problems.map((problem) => (
              <td
                key={problem.id}
                tabIndex={-1}
                {...OPEN_ID_ATTRIBUTE.stamp(problem.id)}
                className="w-px px-0.5 py-1 text-center sm:px-1 sm:py-2"
              >
                <FinalizeCell
                  problem={problem}
                  finality={columnFinality(competition, problem.id, grades, runs)}
                  onFinalize={onFinalize}
                />
              </td>
            ))}

            {/* Nothing under the sum */}
            <td />
          </tr>
        </tfoot>
      </table>
    </div>
  )
}
