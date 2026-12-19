import type { LucideIcon } from 'lucide-react'
import { ArrowRight, FileText, NotebookPen, Play, RotateCcw, Trophy } from 'lucide-react'
import { useLocale, useTranslations } from 'next-intl'
import type { ComponentProps } from 'react'

import { AppLink } from '@/components/shared/components/AppLink'
import { Button } from '@/components/shared/components/Button'
import { assertNever } from '@/components/shared/utils/assert-never'
import type { Locale } from '@/i18n/i18n'

import type { GroupPhase, HostedCompetitionStanding } from '../model/hosted-competition-state'
import type { HostedCompetition } from '../model/hosted-competition-types'
import { competitionAreaHref } from '../services/hosted-competition-routes'

/**
 * Props for the {@link AreaLink} component.
 */
type AreaLinkProps = {
  /** Where it goes. */
  href: ComponentProps<typeof AppLink>['href']
  /** What it is drawn with. */
  icon: LucideIcon
  /** What it says. */
  label: string
}

/**
 * A way into a competition's own area, worded the way the presses beside it are.
 */
function AreaLink({ href, icon: Icon, label }: AreaLinkProps) {
  return (
    <AppLink href={href} plain className="text-link">
      <span className="inline-flex items-center gap-1.5 text-sm font-medium">
        <Icon size={15} />
        {label}
      </span>
    </AppLink>
  )
}

/**
 * Props for the {@link EntryAction} component.
 */
type EntryActionProps = {
  /** The competition being acted on. */
  competition: HostedCompetition
  /** Where its group sits in its own life. */
  phase: GroupPhase
  /** Where the student stands with it. */
  standing: HostedCompetitionStanding
  /** Whether the reader prepares competitions. */
  preparesCompetitions: boolean
  /** Takes the press on the way in. */
  onEnter: () => void
  /** Opens how everybody did in it; null for the practice run, which keeps no results. */
  onOpenResults: (() => void) | null
}

/**
 * The one thing a student can do with one competition, whichever of its lives it is currently in.
 *
 * A group still taking entries offers one press. A group that is over offers the public results, plus the
 * same area: the reader's own work where they were in it, and, once the problems are public, the set with
 * its official solutions where they were not.
 *
 * The press keeps the same word whatever stands in the way, and is never disabled: what it turns into is
 * the guard's call rather than this button's.
 */
export function EntryAction({
  competition,
  phase,
  standing,
  preparesCompetitions,
  onEnter,
  onOpenResults,
}: EntryActionProps) {
  // Competitions copy
  const t = useTranslations('competitions')

  // The active locale
  const locale = useLocale() as Locale

  // The way into the area
  const areaHref = competitionAreaHref(competition.slug[locale])

  // Over, so the way in is gone and both of the things it left behind are open to everybody. They are its
  // own, not its group's: each category was a different problem set answered by a different set of people.
  // A clock still running outlives the window, an entry ending on its own length
  if (phase === 'closed' && standing.kind !== 'running') {
    // Whether the reader was in this one
    const wasInIt = standing.kind !== 'none'

    // Both of the things a closed competition leaves behind, open to everybody: the reader's own work
    // where they were in it and the problems where they were not, then the public results. The results go
    // last because every row has them, and the group is right-aligned, so only its final item sits at a
    // fixed place
    return (
      <>
        {wasInIt ? (
          <AreaLink href={areaHref} icon={NotebookPen} label={t('mySolutions')} />
        ) : (
          competition.problemsPublished && (
            <AreaLink href={areaHref} icon={FileText} label={t('problems')} />
          )
        )}

        {onOpenResults !== null && (
          <Button variant="link" onClick={onOpenResults}>
            <Trophy size={15} />
            {t('results')}
          </Button>
        )}
      </>
    )
  }

  // Whatever the standing leaves them to press
  switch (standing.kind) {
    // Given up for the problems, which is what is waiting for them in there, with the solutions beside
    // them: giving the entry up is saying they are not competing here
    case 'forfeited':
      return <AreaLink href={areaHref} icon={FileText} label={t('problems')} />

    // Inside, and the way back to the clock they left running. The loudest thing the page can offer while
    // it is offering it: everything else here waits, and this one is being spent
    case 'running':
      return <AreaLink href={areaHref} icon={Play} label={t('continue')} />

    // Taken, so what the entry bought is back in the area it was spent in: their own work, and the
    // solutions the end of a run opens. The practice one is the only competition anybody gets a second go
    // at, and that offer comes second: taking it again starts a new clock, which closes the solutions the
    // last run just opened
    case 'done':
      return (
        <>
          <AreaLink href={areaHref} icon={NotebookPen} label={t('mySolutions')} />

          {phase === 'practice' && (
            <Button variant="link" onClick={onEnter}>
              <RotateCcw size={15} />
              {t('tryAgain')}
            </Button>
          )}
        </>
      )

    // Untaken, so the group decides: one that has not opened yet has nothing to press, and an open one
    // offers the way in. A reader who prepares competitions is offered it either way
    case 'none': {
      // No paper picked yet, which an entry would be spent on with nothing to serve, or a group
      // that takes no entry from this reader yet
      const hasNothingToPress =
        !competition.problemsReady || (phase === 'upcoming' && !preparesCompetitions)

      // The press itself, worded for what the group is, unless there is nothing to press
      return hasNothingToPress ? null : (
        <Button variant="link" onClick={onEnter}>
          <ArrowRight size={15} />
          {phase === 'practice' ? t('try') : t('enter')}
        </Button>
      )
    }

    // Every standing is handled above
    default:
      return assertNever(standing)
  }
}
