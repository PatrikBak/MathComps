'use client'

import { ArrowDownUp } from 'lucide-react'
import { useLocale, useTranslations } from 'next-intl'
import { useRef } from 'react'

import { useCategoryName } from '@/components/domain/hosted-competition-category/use-category-name'
import { useEntryWindowLabel } from '@/components/features/hosted-competitions/hooks/use-entry-window-label'
import { Button } from '@/components/shared/components/Button'
import { ConfirmDialog } from '@/components/shared/components/ConfirmDialog'
import { FetchStatePlaceholder } from '@/components/shared/components/FetchStatePlaceholder'
import { WaitingChangeButton } from '@/components/shared/components/WaitingChangeButton'
import { cn } from '@/components/shared/utils/css-utils'
import { useResortableOrder } from '@/hooks/use-resortable-order'
import { useStepHotkeys } from '@/hooks/use-step-hotkeys'
import type { Locale } from '@/i18n/i18n'

import { AdminConversationDialog } from '../../conversation/components/AdminConversationDialog'
import { useColumnFinalizing } from '../hooks/use-column-finalizing'
import { useGradingBoard } from '../hooks/use-grading-board'
import type { GradingGroup } from '../model/grading-types'
import { GradeClaimControl } from './GradeClaimControl'
import { GradingGrid } from './GradingGrid'
import { RunMarker } from './RunMarker'

/**
 * Props for the {@link GradingBoard} component.
 */
type GradingBoardProps = {
  /** What addresses the group being graded. */
  groupSlug: string
}

/**
 * One group's grading board: pick a competition where the group runs several at their levels, see every student on
 * every problem, open one to grade it.
 */
export function GradingBoard({ groupSlug }: GradingBoardProps) {
  // Grading copy
  const t = useTranslations('admin.grading')

  // Counted nouns, which decline with the number in front of them
  const tPlurals = useTranslations('plurals')

  // What each level is called
  const categoryName = useCategoryName()

  // The board and every way of moving about it
  const board = useGradingBoard(groupSlug)

  // Walking the pairs from the keyboard
  useStepHotkeys(board.selection)

  // The line over the grid
  const progressRef = useRef<HTMLParagraphElement>(null)

  // The rows, each held where it stood when their order was last set so nothing moves under the grader while the
  // board is read again, whether a change waits, the grid, and the way to show the latest rows from its top
  const { shown, isChangeWaiting, listRef, resortFromTop } = useResortableOrder({
    items: board.rows,
    keyOf: (row) => row.user.id,
    // The order set again as another competition comes on screen and as another order is asked for
    resetKey: JSON.stringify([board.competition?.roundId ?? null, board.sort]),
    // A student writing for the first time waits until the order is set again, unless the board has shown nobody
    // since it was set
    newcomerPlace: 'waiting',
    // The focus on the line over the grid as the way to show the latest rows leaves
    focusTarget: progressRef,
  })

  // Making a whole column final, once confirmed
  const finalizing = useColumnFinalizing()

  // The open student's run, while a student is open
  const openRun =
    board.studentProblem === null ? undefined : board.runs.get(board.studentProblem.user.id)

  // The open pair's grade, with who holds it, while a pair is open
  const openSummary =
    board.selection.openId === null ? undefined : board.grades.get(board.selection.openId)

  return (
    <div className="mx-auto w-full max-w-4xl">
      {/* What this is */}
      <h1 className="text-xl font-bold text-foreground hyphens-none sm:text-2xl">{t('title')}</h1>
      <GroupSubtitle group={board.group} />

      {/* The board, or whatever stands in its place */}
      {board.competition === null ? (
        <FetchStatePlaceholder
          uiState={board.uiState}
          className="mt-10 flex flex-col items-center gap-2 text-center"
          empty={<p className="text-sm text-muted">{t('empty')}</p>}
          failed={<p className="text-sm text-muted">{t('loadFailed')}</p>}
        />
      ) : (
        <>
          {/* The levels to pick between, the students, and how far grading has got */}
          <div
            className={cn(
              'mt-4 flex flex-col sm:mt-6',
              // Without level buttons the gap matches the margin above, so the lines of text sit evenly spaced
              board.competition.category === null ? 'gap-4 sm:gap-6' : 'gap-3 sm:gap-4'
            )}
          >
            {/* The levels to pick between, where the group has them, and how many students it has */}
            <div className="flex flex-wrap items-center gap-1 sm:gap-2">
              {/* Each competition at a level, with how many students its board holds */}
              {board.competitions.map(({ roundId, category, entrants }) => {
                // A group's sole competition runs at no level, so there is nothing to pick it by
                if (category === null) {
                  return null
                }

                // Whether this level is the one the board shows, its button filled and its count read in the brighter grey
                const isPicked = roundId === board.competition?.roundId

                // The level's button
                return (
                  <Button
                    key={roundId}
                    size="sm"
                    shape="pill"
                    className="min-h-7 gap-1 px-2.5 text-xs sm:min-h-9 sm:gap-2 sm:px-3 sm:text-sm"
                    variant={isPicked ? 'primary' : 'secondary'}
                    aria-pressed={isPicked}
                    onClick={() => board.selectCategory(category)}
                  >
                    {categoryName(category)}
                    <span
                      className={cn(
                        'text-[10px] sm:text-xs',
                        isPicked ? 'text-muted-foreground' : 'text-muted'
                      )}
                    >
                      {entrants.length}
                    </span>
                  </Button>
                )
              })}

              {/* Students across every competition, each once */}
              <span className="ml-1 text-xs text-muted first:ml-0 sm:ml-2 sm:text-sm">
                {tPlurals('students', { count: board.studentCount })}
              </span>
            </div>

            {/* How far it has got */}
            <p
              // Takes the focus as the way to show the latest rows leaves
              ref={progressRef}
              tabIndex={-1}
              // On a narrow screen, far enough above the grid for the button between them to cover neither
              className="mb-5 text-xs text-muted focus:outline-hidden sm:text-sm md:mb-0"
            >
              {t.rich('progress', {
                graded: board.progress.graded,
                total: board.progress.total,
                final: board.progress.final,
                count: (chunks) => <span className="font-semibold text-foreground">{chunks}</span>,
              })}
            </p>
          </div>

          {/* The offer to show the rows as the latest read has them, once it moves them or brings a student */}
          <WaitingChangeButton
            label={t('showWhatsNew')}
            icon={ArrowDownUp}
            isWaiting={isChangeWaiting}
            onShow={resortFromTop}
            fallbackRef={progressRef}
          />

          {/* Every student on every problem */}
          <div ref={listRef}>
            <GradingGrid
              competition={board.competition}
              rows={shown}
              standings={board.rows}
              grades={board.grades}
              runs={board.runs}
              sort={board.sort}
              onSort={board.setSort}
              onOpen={board.selection.open}
              onFinalize={finalizing.ask}
            />
          </div>

          {/* The pair being graded */}
          <AdminConversationDialog
            selection={board.selection}
            studentProblem={board.studentProblem}
            authorMarker={openRun && <RunMarker run={openRun} />}
            itemAction={openSummary && <GradeClaimControl summary={openSummary} />}
            initialTabId={board.landingTabId}
          />

          {/* The question before a column is made final */}
          {finalizing.asking !== null && (
            <ConfirmDialog
              isOpen
              onClose={finalizing.dismiss}
              onConfirm={finalizing.confirm}
              title={t('finalize.title', { number: finalizing.asking.problem.number })}
              message={
                <>
                  {t('finalize.message', {
                    number: finalizing.asking.problem.number,
                    count: finalizing.asking.column.userIds.length,
                    unmarked: finalizing.asking.column.unmarked,
                  })}
                  {finalizing.asking.column.waiting > 0 && (
                    <span className="mt-1 block">
                      {t('finalize.waiting', { count: finalizing.asking.column.waiting })}
                    </span>
                  )}
                </>
              }
              confirmText={t('finalize.confirm')}
              variant="default"
            />
          )}
        </>
      )}
    </div>
  )
}

/**
 * Props for the {@link GroupSubtitle} component.
 */
type GroupSubtitleProps = {
  /** The group being graded; null until it has been read. */
  group: GradingGroup | null
}

/**
 * Which group is being graded, by its name and the days it took entries. The line stands empty while the group
 * loads, so the board under it doesn't jump when the name arrives.
 */
function GroupSubtitle({ group }: GroupSubtitleProps) {
  // Grading copy
  const t = useTranslations('admin.grading')

  // The language the group is named in
  const locale = useLocale() as Locale

  // Wording for the window a group takes entries in
  const entryWindowLabel = useEntryWindowLabel()

  // The days the group took entries, once it has arrived
  const entryWindow = group === null ? null : entryWindowLabel(group.opensAt, group.closesAt)

  return (
    <p className="mt-1 min-h-4 text-xs text-muted sm:min-h-5 sm:text-sm">
      {group !== null &&
        entryWindow !== null &&
        t('groupSubtitle', {
          name: group.name[locale],
          opens: entryWindow.opens,
          closes: entryWindow.closes,
        })}
    </p>
  )
}
