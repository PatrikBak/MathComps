'use client'

import { ClipboardCheck, FileText, Timer } from 'lucide-react'
import { useLocale, useTranslations } from 'next-intl'
import type { ReactNode } from 'react'

import { Button } from '@/components/shared/components/Button'
import { SurfacePanel } from '@/components/shared/components/SurfacePanel'
import { assertNever } from '@/components/shared/utils/assert-never'
import { cn } from '@/components/shared/utils/css-utils'
import { formatClockRemaining } from '@/components/shared/utils/duration-utils'
import { useIsAdmin } from '@/hooks/use-is-admin'
import { type Locale, ROUTES } from '@/i18n/i18n'

import { useClockLength } from '../hooks/use-clock-length'
import type { GroupPhase, HostedCompetitionStanding } from '../model/hosted-competition-state'
import { derivePhase, deriveStanding } from '../model/hosted-competition-state'
import type {
  HostedCompetition,
  HostedCompetitionGroup,
  PendingEntry,
} from '../model/hosted-competition-types'
import { CategoryBadge } from './CategoryBadge'
import { MarkingLabel } from './CompetitionResults'
import { EntryAction } from './EntryAction'

/**
 * How each phase tints the card. Only the group taking entries and the practice one are tinted.
 */
const PHASE_PANEL_CLASS: Record<GroupPhase, string> = {
  practice: 'border-info/edge bg-info/wash',
  upcoming: '',
  open: 'border-brand/edge bg-brand/wash',
  closed: '',
}

/**
 * Whether a phase can hold work to grade. Grading starts with the first entry, so an open group can already have
 * some, and the practice group is never graded.
 */
const PHASE_HOLDS_GRADED_WORK: Record<GroupPhase, boolean> = {
  practice: false,
  upcoming: false,
  open: true,
  closed: true,
}

/**
 * Props for the {@link HostedCompetitionGroupPanel} component.
 */
type HostedCompetitionGroupPanelProps = {
  /** The group's row in the list, which names it and says its window. */
  head: ReactNode
  /** Whether the group is open under its row. */
  isOpen: boolean
  /** Where the group stands, said beside its terms on a phone, where the row leaves it out; null for nothing. */
  status: ReactNode
  /** The group, and the competitions that open and close with it. */
  group: HostedCompetitionGroup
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
 * One graded group of the program as a frame round its row in the list. Open, the frame is a card growing down
 * from the row, the row keeping its place; folded, the frame is not drawn and the row stands alone. The row is
 * the same element either way, so it keeps the focus a press gave it.
 *
 * Under the row an open group says what its competitions share: the problem count and the clock, the way into
 * grading for an admin, and what the contest is for a group whose name does not say it all. Under that sits
 * one row per competition, carrying its category, where the student stands and what they can press. A group
 * holding a single competition has one such row, without a category, and none at all when it has nothing to
 * press.
 */
export function HostedCompetitionGroupPanel({
  head,
  isOpen,
  status,
  group,
  now,
  preparesCompetitions,
  onEnter,
  onOpenResults,
}: HostedCompetitionGroupPanelProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // The language the group is named in
  const locale = useLocale() as Locale

  // Whether the reader is an admin
  const isAdmin = useIsAdmin()

  // Where the group sits in its own life
  const phase = derivePhase(group, now)

  // The one competition a group can hold instead of one per category
  const soleCompetition = group.competitions.length === 1 ? group.competitions[0] : undefined

  // What the group's contest is, where its name does not say it all
  const description = group.description?.[locale]

  // Whether the grading press is offered: to admins, once the round opens
  const offersGrading = isAdmin && PHASE_HOLDS_GRADED_WORK[phase]

  // A frame round the row, a card once the group is open. Pulled outward by its border's width, so the row
  // inside it sits exactly where it sits with no frame drawn
  return (
    <SurfacePanel
      radius="xl"
      className={cn(
        '-m-px',
        isOpen ? PHASE_PANEL_CLASS[phase] : 'rounded-none border-transparent bg-transparent'
      )}
    >
      {head}

      {isOpen && (
        <>
          {/* What the group's competitions share, going on from the row at the row's name */}
          <div className="space-y-0.5 pr-3 pb-2.5 pl-[2.125rem] text-sm">
            {/* What it asks, and what can be done about it: the terms on the left, wrapping their facts in their
                own column, and the grading press at the right on the first line. On a phone that says where the
                group stands here, the right column holds the status on its first line and the grading press on
                the next, beside the terms' second line where they wrap */}
            <div
              className={cn(
                'flex items-start gap-x-4',
                status !== null &&
                  'max-sm:grid max-sm:grid-cols-[minmax(0,1fr)_auto] max-sm:gap-y-1'
              )}
            >
              {/* What it asks of whoever takes it, in a column of its own that wraps the facts when the line is
                  short of room */}
              <div
                className={cn(
                  'flex min-w-0 flex-wrap items-center gap-x-4 gap-y-1 max-sm:col-start-1 max-sm:row-start-1',
                  offersGrading && 'max-sm:row-span-2'
                )}
              >
                <CompetitionTerms
                  problemCount={group.problemCount}
                  clockMinutes={group.clockMinutes}
                />
              </div>

              {/* Where the group stands, on a phone */}
              {status !== null && (
                <span className="col-start-2 row-start-1 text-right whitespace-nowrap sm:hidden">
                  {status}
                </span>
              )}

              {/* The way into grading the round, at the line's end beside the terms, which wrap to make room for
                  it */}
              <div className="ml-auto flex flex-wrap items-center justify-end gap-x-4 gap-y-1 empty:hidden max-sm:col-start-2 max-sm:row-start-2 sm:gap-x-5 shrink-0">
                {/* Grading, its box pulled back to the line of words beside it, so a round offering it stands as
                    tall as one that does not */}
                {offersGrading && (
                  <Button
                    href={{ pathname: ROUTES.ADMIN_GRADING, params: { slug: group.slug } }}
                    variant="ghost"
                    size="sm"
                    className="-mx-2 -my-1.5 min-h-8 gap-1.5 px-2"
                  >
                    <ClipboardCheck size={16} aria-hidden />
                    {t('grade')}
                  </Button>
                )}
              </div>
            </div>

            {/* What its contest is */}
            {description !== undefined && <p className="text-muted-foreground">{description}</p>}
          </div>

          {/* And the competitions themselves, one per category, sharing their columns on a wider screen so
              every standing starts where the widest category ends */}
          <div
            className={cn(
              'divide-y divide-hairline border-t border-hairline sm:grid sm:grid-cols-[auto_1fr_auto]',
              // A single competition's row with nothing to press has nothing to say either, so it goes
              soleCompetition !== undefined && '[&:not(:has(a,button))]:hidden'
            )}
          >
            {group.competitions.map((competition) => (
              <CompetitionRow
                key={competition.slug[locale]}
                group={group}
                competition={competition}
                phase={phase}
                now={now}
                preparesCompetitions={preparesCompetitions}
                onEnter={() => onEnter({ group, competition })}
                onOpenResults={() => onOpenResults(competition.slug[locale])}
              />
            ))}
          </div>
        </>
      )}
    </SurfacePanel>
  )
}

/**
 * Props for the {@link CompetitionRow} component.
 */
type CompetitionRowProps = {
  /** The group it belongs to, whose clock the entry runs on. */
  group: HostedCompetitionGroup
  /** The competition this row is about. */
  competition: HostedCompetition
  /** Where its group sits in its own life. */
  phase: GroupPhase
  /** The instant its clock is read against, in epoch milliseconds. */
  now: number
  /** Whether the reader prepares competitions. */
  preparesCompetitions: boolean
  /** Opens the question that has to be answered before the clock starts. */
  onEnter: () => void
  /** Opens how everybody did in it. */
  onOpenResults: () => void
}

/**
 * One competition: one category, where the student stands with it, and the one thing they can do about it.
 */
function CompetitionRow({
  group,
  competition,
  phase,
  now,
  preparesCompetitions,
  onEnter,
  onOpenResults,
}: CompetitionRowProps) {
  // The active locale
  const locale = useLocale() as Locale

  // Where the student stands with it
  const standing = deriveStanding(group, competition, now)

  return (
    // Laid out alike whatever it says. On a narrow screen it is two columns: the category over where the
    // student stands on the left, the presses on the right, side by side where they fit. On a wider one it
    // takes the three shared columns, category, standing and presses, so the rows line up. The row names
    // which competition it is about by its category badge, which every competition of a group of several
    // carries
    <div
      className="flex items-center gap-x-4 py-3 pr-3 pl-[2.125rem] text-sm sm:col-span-3 sm:grid sm:grid-cols-subgrid"
      data-competition-slug={competition.slug[locale]}
    >
      {/* The category, and where the student stands, which several states leave nothing to say. No box of
          its own on a wider screen, where each takes a shared column, a competition at no level starting its
          standing in the first. On a phone it shrinks beside the presses, down to its longest word */}
      <div className="flex flex-col items-start gap-1 sm:contents">
        {competition.category !== null && (
          <span>
            <CategoryBadge category={competition.category} />
          </span>
        )}

        <StandingLabel standing={standing} now={now} />
      </div>

      {/* The ways onward, side by side where they fit beside the category, the later ones going under the
          first where they do not, and never narrower than the widest one */}
      <div className="ml-auto flex flex-wrap items-center justify-end gap-x-5 gap-y-1 empty:hidden sm:col-start-3">
        <EntryAction
          competition={competition}
          phase={phase}
          standing={standing}
          preparesCompetitions={preparesCompetitions}
          onEnter={onEnter}
          onOpenResults={onOpenResults}
        />
      </div>
    </div>
  )
}

/**
 * Props for the {@link StandingLabel} component.
 */
type StandingLabelProps = {
  /** Where the student stands with it. */
  standing: HostedCompetitionStanding
  /** The instant its clock is read against, in epoch milliseconds. */
  now: number
}

/**
 * Where the student stands with one competition, said only when the row's action does not already say it:
 * a clock still running, and how far marking has got.
 *
 * Its own component because the practice bar says it too.
 */
export function StandingLabel({ standing, now }: StandingLabelProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // Say the one thing this standing leaves worth saying
  switch (standing.kind) {
    // Never taken, so there is nothing to say
    case 'none':
      return null

    // Inside, with the clock the whole entry is measured by still running
    case 'running':
      return (
        <span className="font-semibold tabular-nums text-brand-light">
          {t('standing.running', {
            clock: formatClockRemaining(Date.parse(standing.endsAt) - now),
          })}
        </span>
      )

    // Given up for the problems, which the action beside it already says
    case 'forfeited':
      return null

    // Over, so what is left to say is how the marks stand, where the student has any to read
    case 'done':
      return standing.cells !== null ? <MarkingLabel cells={standing.cells} /> : null

    // Every standing is handled above
    default:
      return assertNever(standing)
  }
}

/**
 * Props for the {@link CompetitionTerms} component.
 */
type CompetitionTermsProps = {
  /** How many problems the set holds. */
  problemCount: number
  /** How long the student's own clock runs, in minutes. */
  clockMinutes: number
}

/**
 * What a competition asks of whoever takes it: how many problems, and how long they get.
 *
 * Two facts rather than one string, each behind the icon its own kind carries elsewhere on the page. The
 * problem count stays on one line, and a long clock wraps inside its column.
 */
export function CompetitionTerms({ problemCount, clockMinutes }: CompetitionTermsProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // Wording for how long a clock runs
  const clockLength = useClockLength()

  return (
    <>
      <span className="inline-flex items-center gap-1.5 whitespace-nowrap text-muted">
        <FileText size={14} />
        {t('problemCount', { count: problemCount })}
      </span>
      <span className="inline-flex items-center gap-1.5 text-muted">
        <Timer size={14} />
        {clockLength(clockMinutes)}
      </span>
    </>
  )
}
