'use client'

import { useLocale, useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { cn } from '@/components/shared/utils/css-utils'
import type { Locale } from '@/i18n/i18n'

import { ROUND_ATTRIBUTE } from '../constants/round-list-attributes'
import { usePreloadCompetitionResults } from '../hooks/use-competition-results'
import { useHostedStats } from '../hooks/use-hosted-stats'
import { useOpenedRounds } from '../hooks/use-opened-rounds'
import { useRevealAddressedRound } from '../hooks/use-reveal-addressed-round'
import { useRoundStatus } from '../hooks/use-round-status'
import { useShownRound } from '../hooks/use-shown-round'
import type { GroupPhase, SchoolYearRun } from '../model/hosted-competition-state'
import { derivePhase } from '../model/hosted-competition-state'
import type { HostedCompetitionGroup, PendingEntry } from '../model/hosted-competition-types'
import { FinishedRoundsTotals } from './FinishedRoundsTotals'
import { HostedCompetitionGroupPanel } from './HostedCompetitionGroupPanel'
import { RoundRow } from './RoundRow'
import { SchoolYearMenu } from './SchoolYearMenu'

/**
 * Props for the {@link RoundList} component.
 */
type RoundListProps = {
  /** Every graded round, one run per school year, the newest year first. */
  years: SchoolYearRun[]
  /** The instant every clock on the page is read against, in epoch milliseconds. */
  now: number
  /** Whether the reader prepares competitions. */
  preparesCompetitions: boolean
  /** Opens the question that has to be answered before any clock starts. */
  onEnter: (pending: PendingEntry) => void
  /** Opens one competition's results, by its slug. */
  onOpenResults: (competitionSlug: string) => void
}

/**
 * The parts the list is made of.
 */
type RoundListPartKind = 'scheduled' | 'finished'

/**
 * Which part of the list a round of each phase is drawn in. The practice group is never in the list.
 */
const PART_OF_PHASE: Record<GroupPhase, RoundListPartKind | null> = {
  practice: null,
  upcoming: 'scheduled',
  open: 'scheduled',
  closed: 'finished',
}

/**
 * One part of the list: a heading, what stands under it, and the rounds it holds.
 */
type RoundListPart = {
  /** What the part is. */
  heading: string
  /** What stands under the heading before the rounds, or null where nothing does. */
  lead: ReactNode
  /** Its rounds, in the order they are drawn. */
  rounds: HostedCompetitionGroup[]
}

/**
 * The rounds of one school year, a row each, in two parts that never change while the reader opens rounds: the
 * rounds taking entries and the ones to come, in the order they open, then the finished ones, newest first. Any
 * row opens its round in place, a card drawn round the row and growing down from it, and folds it again,
 * leaving every other round as it was; the rounds taking entries start open. The school year is picked from a
 * menu at the end of the first heading, once the board holds more than one.
 *
 * The round the reader opens goes on the address, and an address naming a round opens the list on it.
 */
export function RoundList({
  years,
  now,
  preparesCompetitions,
  onEnter,
  onOpenResults,
}: RoundListProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // The language the rounds' competitions are read in
  const locale = useLocale() as Locale

  // The round the board is on, and the ways to move it
  const { shown, addressedSlug, pick, pickYear } = useShownRound({ years, now })

  // Which rounds are open in the list, and the way to open or fold one
  const { isOpen, toggle } = useOpenedRounds({ shown, addressedSlug, now, pick })

  // What the server says about the finished rounds
  const stats = useHostedStats()

  // The list, with the round a link names brought to the top of the window. It is complete once the stats have added
  // their lines
  const listRef = useRevealAddressedRound({
    slug: addressedSlug,
    isListComplete: stats !== undefined,
  })

  // A function which says where a round stands
  const statusOf = useRoundStatus(now)

  // The shown round's results, read early once it has closed, so a press on Results finds the table there
  usePreloadCompetitionResults(
    shown !== undefined && derivePhase(shown.round, now) === 'closed'
      ? shown.round.competitions.map((competition) => competition.slug[locale])
      : []
  )

  // Nothing graded announced yet, so there is nothing to lay out
  if (shown === undefined) {
    return null
  }

  // The school year the list shows
  const shownYear = shown.year

  // A function which picks out the rounds of the shown year that belong to a part, in the order they open
  const roundsOf = (kind: RoundListPartKind) =>
    shownYear.groups.filter((group) => PART_OF_PHASE[derivePhase(group, now)] === kind)

  // The finished rounds, newest first
  const finishedRounds = roundsOf('finished').toReversed()

  // The parts of the list, the ones with no rounds left out: the rounds taking entries and the ones to come,
  // in the order they open, then the finished ones, with what they left behind said under their heading
  const parts: RoundListPart[] = [
    { heading: t('scheduledRoundsHeading'), lead: null, rounds: roundsOf('scheduled') },
    {
      heading: t('finishedRoundsHeading'),
      lead: <FinishedRoundsTotals groups={finishedRounds} startYear={shownYear.startYear} />,
      rounds: finishedRounds,
    },
  ].filter((part) => part.rounds.length > 0)

  /**
   * Draws one round: its row, in a frame that turns into a card holding the round itself once the round is open.
   *
   * @param group - The round.
   * @param index - Where it stands in its part of the list.
   * @param groups - The rounds of its part, in the order they are drawn.
   *
   * @returns Its block of the list.
   */
  function renderRound(
    group: HostedCompetitionGroup,
    index: number,
    groups: HostedCompetitionGroup[]
  ) {
    // Whether the round is open in the list
    const isRoundOpen = isOpen(group)

    // The rule over the round, left out beside a card, whose edge stands in for it, and kept as room either
    // way so nothing moves when it goes
    const hasRuleAbove = !isRoundOpen && !isOpen(groups[index - 1])

    // Where the round stands, drawn in its row, and in its card on a phone once it is open
    const status = statusOf(group)

    // The round's row
    const row = (
      <RoundRow
        group={group}
        status={status}
        isOpen={isRoundOpen}
        onToggle={() => toggle(group.slug)}
      />
    )

    return (
      <div
        key={group.slug}
        {...ROUND_ATTRIBUTE.stamp(group.slug)}
        className={cn(
          // A jump to the round stops it right under the header. The gap other jumps leave there would show the end of
          // the round above
          'scroll-mt-(--header-height) border-t py-1',
          hasRuleAbove ? 'border-hairline' : 'border-transparent'
        )}
      >
        {/* The row, in the frame that holds the round once opened */}
        <HostedCompetitionGroupPanel
          head={row}
          isOpen={isRoundOpen}
          status={status}
          group={group}
          now={now}
          preparesCompetitions={preparesCompetitions}
          onEnter={onEnter}
          onOpenResults={onOpenResults}
        />
      </div>
    )
  }

  /**
   * Draws one part of the list under its heading.
   *
   * @param part - The part.
   * @param partIndex - Where it stands among the parts drawn.
   *
   * @returns The part.
   */
  function renderPart(part: RoundListPart, partIndex: number) {
    return (
      <section key={part.heading} className="mb-8 last:mb-0">
        {/* The heading, with the school year menu at the end of the first one */}
        <div className="mb-1 flex items-center justify-between gap-3">
          <h2 className="px-3 text-sm font-semibold text-foreground">{part.heading}</h2>
          {partIndex === 0 && (
            <SchoolYearMenu years={years} shownYear={shownYear} onPick={pickYear} />
          )}
        </div>

        {/* What stands under the heading */}
        {part.lead}

        {/* The rounds, each over its own rule, and the part's closing rule unless a card closes it */}
        <div
          className={cn(
            'border-b',
            isOpen(part.rounds.at(-1)) ? 'border-transparent' : 'border-hairline'
          )}
        >
          {part.rounds.map(renderRound)}
        </div>
      </section>
    )
  }

  return <div ref={listRef}>{parts.map(renderPart)}</div>
}
