import { HOSTED_COMPETITION_CATEGORIES } from '@/components/domain/hosted-competition-category/hosted-competition-category'
import type {
  EntryReadiness,
  HostedCompetition,
  HostedCompetitionEntry,
  HostedCompetitionGroup,
  HostedCompetitionsView,
} from '@/components/features/hosted-competitions/model/hosted-competition-types'
import { assertNever } from '@/components/shared/utils/assert-never'
import { formatMonthAndYear } from '@/components/shared/utils/date-utils'
import { DAY_MS, MINUTE_MS, SECOND_MS } from '@/components/shared/utils/time-units'
import type { LocalizedString } from '@/i18n/i18n'

/**
 * The world a {@link HostedState} opens on: every group the surface lists, the competitions inside each
 * of them, the entry the student holds, and what their account already has.
 */

/** How many problems a competition's set holds. */
export const PROBLEMS_PER_COMPETITION = 3

/** How long a competition's clock runs, in minutes. */
export const CLOCK_MINUTES = 120

/** How long past the end of an entry the fake still takes a note about a solution, in minutes. */
const NOTE_GRACE_MINUTES = 30

/** How long the practice competition's clock runs, in minutes. Short enough to watch it run out. */
const PRACTICE_CLOCK_MINUTES = 1

/** How long a group takes entries for, in days. */
const WINDOW_DAYS = 13

/** The category the entered states put the student inside. */
const ENTERED_CATEGORY_INDEX = 1

/** The competition the specs enter, one of those the open group runs, as English addresses it. */
export const COMPETITION_SLUG = 'open-intermediate'

/** A competition of the group that has not opened yet, which nobody ordinary can enter or read. */
export const UPCOMING_COMPETITION_SLUG = 'upcoming-intermediate'

/** The round the specs enter, which runs {@link COMPETITION_SLUG}. */
export const OPEN_ROUND_SLUG = 'open'

/** The round that has not opened yet, which runs {@link UPCOMING_COMPETITION_SLUG}. */
export const UPCOMING_ROUND_SLUG = 'upcoming'

/** The round that closed three weeks ago. */
export const CLOSED_ROUND_SLUG = 'past-21'

/** The round named for a preparation that closed a month ago, whose one competition offers its problems. */
export const CLOSED_SPECIAL_ROUND_SLUG = 'closed-special'

/** The rounds of the earlier school year {@link withEarlierSchoolYear} adds, the older one first. */
export const EARLIER_ROUND_SLUGS = ['earlier-first', 'earlier-second']

/** The month the earlier school year's first round opens in, counting January as zero. */
const EARLIER_AUTUMN_MONTH = 9

/** What the group named for the national round says its contest is. */
export const PREPARATION_DESCRIPTION: LocalizedString = {
  sk: 'Celoštátne kolo nanečisto.',
  cs: 'Celostátní kolo nanečisto.',
  en: 'A mock national round.',
}

/**
 * Names one competition in every language.
 *
 * English carries the bare slug and every other language wears its own suffix, the way the real slugs differ
 * per language. Every seeding path names a competition by its English one, so a lookup reading only the
 * reader's own wording finds nothing rather than passing.
 *
 * @param name - The slug English addresses it by.
 *
 * @returns The slug in every language.
 */
function slugsOf(name: string): LocalizedString {
  // The bare name, plus one per other language
  return { sk: `${name}-sk`, cs: `${name}-cs`, en: name }
}

/**
 * Which state the student is in when the page opens.
 *
 * Only what cannot coexist gets a name of its own. Everything a student can hold at the same time as
 * something else is in every one of them at once.
 */
export type HostedState =
  /** Everything an entry needs, and nothing taken yet. */
  | 'ready'
  /** Forty minutes into a two-hour clock. */
  | 'running'
  /** A minute and a half off running out. */
  | 'expiring'
  /** Closed early, an hour ago. */
  | 'finished'
  /** Given up half an hour ago for the problems, so no clock ever ran. */
  | 'forfeited'
  /** Signed up and never named themselves, so the gate has something to hold back. */
  | 'gate-blocked'
  /** Everything in place except the rules, which is a first entry ever. */
  | 'first-entry'
  /**
   * Prepares competitions, with an account holding nothing but a name and the address on the
   * MathComps organization's list, and no rules ever accepted. Such an account tries the papers
   * and hammers the examiner rather than competes, and the fields it is never asked for are part
   * of what preparing them means.
   */
  | 'prepares-competitions'

/**
 * What the student did in one group that has closed.
 */
type PastSeed = {
  /** How many days ago it closed. */
  closedDaysAgo: number
  /** Which categories they entered, by index. */
  entries: number[]
}

/**
 * Every group behind the open one, newest first.
 *
 * Written out rather than generated, the point being the states they cover: two categories taken in one
 * group, one taken in each of two others, and one group skipped entirely.
 */
const PAST_SEEDS: PastSeed[] = [
  { closedDaysAgo: 21, entries: [0, 1] },
  { closedDaysAgo: 52, entries: [1] },
  { closedDaysAgo: 83, entries: [2] },
  { closedDaysAgo: 114, entries: [] },
]

/**
 * Builds an entry that ran its full clock and was closed at the end of it.
 *
 * @param endedAtMs - When it ended, in epoch milliseconds.
 *
 * @returns The entry.
 */
function pastEntry(endedAtMs: number): HostedCompetitionEntry {
  // A clock that ran its full length, so it started one whole clock before it ended
  return {
    kind: 'sat',
    startedAt: new Date(endedAtMs - CLOCK_MINUTES * MINUTE_MS).toISOString(),
    finishedAt: new Date(endedAtMs).toISOString(),
    cells: null,
  }
}

/**
 * Builds the entry a state puts on the open group.
 *
 * @param state - Which state to build.
 * @param now - The instant the times are measured from, in epoch milliseconds.
 *
 * @returns The entry, or null for a state nobody has entered in.
 */
function openEntry(state: HostedState, now: number): HostedCompetitionEntry | null {
  // Only a state that has spent an entry puts one on the group
  switch (state) {
    // Forty minutes in, with most of the clock still to run
    case 'running':
      return {
        kind: 'sat',
        startedAt: new Date(now - 40 * MINUTE_MS).toISOString(),
        finishedAt: null,
        cells: null,
      }

    // A minute and a half off running out
    case 'expiring':
      return {
        kind: 'sat',
        startedAt: new Date(now - CLOCK_MINUTES * MINUTE_MS + 90 * SECOND_MS).toISOString(),
        finishedAt: null,
        cells: null,
      }

    // Closed early, an hour ago
    case 'finished':
      return pastEntry(now - 60 * MINUTE_MS)

    // Given up half an hour ago for the problems, so no clock was ever started
    case 'forfeited':
      return { kind: 'forfeited', forfeitedAt: new Date(now - 30 * MINUTE_MS).toISOString() }

    // Every other state leaves it untouched
    case 'ready':
    case 'gate-blocked':
    case 'first-entry':
    case 'prepares-competitions':
      return null

    // Every state is handled above
    default:
      return assertNever(state)
  }
}

/**
 * Builds one group's competitions, one per category.
 *
 * @param groupId - Which group they belong to.
 * @param entryFor - The entry each category carries, by index.
 * @param problemsPublished - Whether their problems can be read, which only a closed group's can.
 *
 * @returns One competition per category.
 */
function buildCompetitions(
  groupId: string,
  entryFor: (index: number) => HostedCompetitionEntry | null,
  problemsPublished: boolean
): HostedCompetition[] {
  // One competition per category, all of them on the same terms, the upcoming group overriding one of them
  // below
  return HOSTED_COMPETITION_CATEGORIES.map((category, index) => ({
    slug: slugsOf(`${groupId}-${category}`),
    category,
    entry: entryFor(index),
    problemsPublished,
    problemsReady: true,
  }))
}

/**
 * Builds the single competition a specially named group runs.
 *
 * @param groupId - Which group it belongs to.
 * @param entry - The entry it carries, if any.
 * @param problemsPublished - Whether its problems can be read.
 *
 * @returns The one competition, which carries no category: the group's own name says who it is for.
 */
function buildSoloCompetition(
  groupId: string,
  entry: HostedCompetitionEntry | null,
  problemsPublished: boolean
): HostedCompetition[] {
  // The one competition, named after its group since no category tells it apart
  return [
    {
      slug: slugsOf(`${groupId}-set`),
      category: null,
      entry,
      problemsPublished,
      problemsReady: true,
    },
  ]
}

/**
 * Names a group after the month it opens in, which is what most of them are called.
 *
 * Written from the dates rather than fixed, so they move with the clock instead of drifting behind it.
 *
 * @param opensAtMs - When the group opens, in epoch milliseconds.
 *
 * @returns The name, in every language.
 */
function monthNames(opensAtMs: number): LocalizedString {
  // The instant the month is read off
  const instant = new Date(opensAtMs).toISOString()

  // The same month, written the way each language writes it
  return {
    sk: formatMonthAndYear(instant, 'sk'),
    cs: formatMonthAndYear(instant, 'cs'),
    en: formatMonthAndYear(instant, 'en'),
  }
}

/**
 * Builds everything the surface reads for a state.
 *
 * @param state - Which state to build.
 *
 * @returns Every group, in the order they are listed.
 */
export function buildView(state: HostedState): HostedCompetitionsView {
  // The moment every time on the page is measured from. It is the real clock, so which school year each
  // round falls in depends on the day a spec runs, and a spec has to hold on any day
  const now = Date.now()

  // A student on their very first visit has taken nothing at all
  const isNewcomer = state === 'first-entry'

  // Whether this reader prepares competitions
  const preparesCompetitions = state === 'prepares-competitions'

  // The practice one, which never closes and never publishes results
  const practice: HostedCompetitionGroup = {
    id: 'practice',
    slug: 'practice',
    name: { sk: 'Skúšobná súťaž', cs: 'Zkušební soutěž', en: 'Practice competition' },
    description: null,
    problemCount: PROBLEMS_PER_COMPETITION,
    clockMinutes: PRACTICE_CLOCK_MINUTES,
    opensAt: new Date(now - 200 * DAY_MS).toISOString(),
    closesAt: null,
    competitions: buildSoloCompetition('practice', null, false),
  }

  // One the program named itself rather than after a month, running a single competition
  const preparationOpensAt = now + 9 * DAY_MS
  const preparation: HostedCompetitionGroup = {
    id: 'preparation',
    slug: 'preparation',
    name: {
      sk: 'Príprava na celoštátne kolo A',
      cs: 'Příprava na celostátní kolo A',
      en: 'National round A preparation',
    },
    description: PREPARATION_DESCRIPTION,
    problemCount: PROBLEMS_PER_COMPETITION,
    clockMinutes: CLOCK_MINUTES,
    opensAt: new Date(preparationOpensAt).toISOString(),
    closesAt: new Date(preparationOpensAt + WINDOW_DAYS * DAY_MS).toISOString(),
    competitions: buildSoloCompetition('preparation', null, false),
  }

  // The one announced but not started
  const upcomingOpensAt = now + 24 * DAY_MS
  const upcoming: HostedCompetitionGroup = {
    id: 'upcoming',
    slug: 'upcoming',
    name: monthNames(upcomingOpensAt),
    description: null,
    problemCount: PROBLEMS_PER_COMPETITION,
    clockMinutes: CLOCK_MINUTES,
    opensAt: new Date(upcomingOpensAt).toISOString(),
    closesAt: new Date(upcomingOpensAt + WINDOW_DAYS * DAY_MS).toISOString(),
    // Its hardest category was announced before anybody picked its problems, which offers a way in to
    // nobody, a reader who prepares competitions included
    competitions: buildCompetitions('upcoming', () => null, false).map((competition) => ({
      ...competition,
      problemsReady: competition.category !== 'advanced',
    })),
  }

  // The one taking entries, plus whatever the state put on it
  const openOpensAt = now - 6 * DAY_MS
  const open: HostedCompetitionGroup = {
    id: 'open',
    slug: 'open',
    name: monthNames(openOpensAt),
    description: null,
    problemCount: PROBLEMS_PER_COMPETITION,
    clockMinutes: CLOCK_MINUTES,
    opensAt: new Date(openOpensAt).toISOString(),
    closesAt: new Date(openOpensAt + WINDOW_DAYS * DAY_MS).toISOString(),
    competitions: buildCompetitions(
      'open',
      (index) => (index === ENTERED_CATEGORY_INDEX ? openEntry(state, now) : null),
      false
    ),
  }

  // A specially named one taking entries right now
  const openSpecialOpensAt = now - 3 * DAY_MS
  const openSpecial: HostedCompetitionGroup = {
    id: 'open-special',
    slug: 'open-special',
    name: {
      sk: 'Príprava na krajské kolo A',
      cs: 'Příprava na krajské kolo A',
      en: 'Regional round A preparation',
    },
    description: {
      sk: 'Krajské kolo nanečisto.',
      cs: 'Krajské kolo nanečisto.',
      en: 'A mock regional round.',
    },
    problemCount: PROBLEMS_PER_COMPETITION,
    clockMinutes: CLOCK_MINUTES,
    opensAt: new Date(openSpecialOpensAt).toISOString(),
    closesAt: new Date(openSpecialOpensAt + WINDOW_DAYS * DAY_MS).toISOString(),
    competitions: buildSoloCompetition('open-special', openEntry(state, now), false),
  }

  // And one that is over, sat by everybody but the newcomer
  const closedSpecialClosedAt = now - 34 * DAY_MS
  const closedSpecial: HostedCompetitionGroup = {
    id: 'closed-special',
    slug: 'closed-special',
    name: {
      sk: 'Príprava na školské kolo A',
      cs: 'Příprava na školní kolo A',
      en: 'School round A preparation',
    },
    description: {
      sk: 'Školské kolo nanečisto.',
      cs: 'Školní kolo nanečisto.',
      en: 'A mock school round.',
    },
    problemCount: PROBLEMS_PER_COMPETITION,
    clockMinutes: CLOCK_MINUTES,
    opensAt: new Date(closedSpecialClosedAt - WINDOW_DAYS * DAY_MS).toISOString(),
    closesAt: new Date(closedSpecialClosedAt).toISOString(),
    competitions: buildSoloCompetition(
      'closed-special',
      isNewcomer ? null : pastEntry(closedSpecialClosedAt - 3 * DAY_MS),
      true
    ),
  }

  // Everything behind them
  const past: HostedCompetitionGroup[] = PAST_SEEDS.map((seed) => {
    // The fortnight it took entries in, counted back from the day it closed
    const closedAt = now - seed.closedDaysAgo * DAY_MS
    const opensAt = closedAt - WINDOW_DAYS * DAY_MS

    // What its competitions are named after
    const id = `past-${seed.closedDaysAgo}`

    // The group, named after the month it opened in
    return {
      id,
      slug: id,
      name: monthNames(opensAt),
      description: null,
      problemCount: PROBLEMS_PER_COMPETITION,
      clockMinutes: CLOCK_MINUTES,
      opensAt: new Date(opensAt).toISOString(),
      closesAt: new Date(closedAt).toISOString(),
      competitions: buildCompetitions(
        id,
        (index) => {
          // A newcomer has nothing behind them, and neither does a category they sat out
          return isNewcomer || !seed.entries.includes(index)
            ? // Nothing on that category
              null
            : // The entry they sat, two days before the group closed
              pastEntry(closedAt - 2 * DAY_MS)
        },
        true
      ),
    }
  })

  // Every group there is to show, on the terms the program runs on and this reader's standing against
  // them
  return {
    groups: [practice, preparation, upcoming, open, openSpecial, closedSpecial, ...past],
    noteGraceMinutes: NOTE_GRACE_MINUTES,
    preparesCompetitions,
  }
}

/**
 * Adds a school year older than every round the view holds, whose rounds are all over.
 *
 * The rounds {@link buildView} builds reach back only as far as the real clock puts them, so they span two
 * school years on some days of the year and one on the rest. The rounds added here land two calendar years
 * before the first of those whatever the day, so the year they form is always the oldest.
 *
 * @param view - The view to add the year to.
 *
 * @returns The view with the earlier year's rounds added, the oldest of them first among the new ones.
 */
export function withEarlierSchoolYear(view: HostedCompetitionsView): HostedCompetitionsView {
  // When the first graded round opens, the practice competition never closing and so left out
  const firstOpensAt = Math.min(
    ...view.groups
      .filter((group) => group.closesAt !== null)
      .map((group) => Date.parse(group.opensAt))
  )

  // The calendar year two before the one the first round opens in, whose autumn belongs to a school year no
  // round of the view is in
  const earlierYear = new Date(firstOpensAt).getUTCFullYear() - 2

  // One round per slug, each opening a month after the one before
  const rounds = EARLIER_ROUND_SLUGS.map((slug, index): HostedCompetitionGroup => {
    // The first of the month it opens in
    const opensAt = Date.UTC(earlierYear, EARLIER_AUTUMN_MONTH + index, 1)

    // The end of the fortnight it took entries in
    const closedAt = opensAt + WINDOW_DAYS * DAY_MS

    // The round, named after the month it opened in
    return {
      id: slug,
      slug,
      name: monthNames(opensAt),
      description: null,
      problemCount: PROBLEMS_PER_COMPETITION,
      clockMinutes: CLOCK_MINUTES,
      opensAt: new Date(opensAt).toISOString(),
      closesAt: new Date(closedAt).toISOString(),
      competitions: buildCompetitions(slug, () => null, true),
    }
  })

  // The view as it was, and the earlier rounds with it
  return { ...view, groups: [...view.groups, ...rounds] }
}

/**
 * The view as the real backend puts it on the wire, which reads {@link HostedCompetition.problemsPublished}
 * as `preparesCompetitions || the embargo has lifted` and so hands a reader who prepares competitions every
 * round as published.
 *
 * Folded in here rather than into what {@link buildView} builds, so the fake keeps each round's own embargo
 * to answer its other rules with.
 *
 * @param view - The view the fake holds.
 *
 * @returns The view as this reader receives it.
 */
export function asServedView(view: HostedCompetitionsView): HostedCompetitionsView {
  // An ordinary reader receives what the fake holds
  if (!view.preparesCompetitions) {
    return view
  }

  // A reader who prepares competitions reads every set as published, however far off its own instant is
  return {
    ...view,
    groups: view.groups.map((group) => ({
      ...group,
      competitions: group.competitions.map((competition) => ({
        ...competition,
        problemsPublished: true,
      })),
    })),
  }
}

/**
 * Builds the readiness a state starts from.
 *
 * @param state - Which state to build.
 *
 * @returns Whether the student has what an entry needs of them.
 */
export function buildReadiness(state: HostedState): EntryReadiness {
  // What each state leaves the student holding
  switch (state) {
    // Signed up and never named themselves, so the gate has something to hold back
    case 'gate-blocked':
      return {
        hasUsername: false,
        hasAnsweredGraduation: true,
        hasEmail: false,
        hasAcceptedRules: true,
        hasHiddenProfilePrompt: false,
      }

    // Everything in place except the rules, which is a first entry ever
    case 'first-entry':
      return {
        hasUsername: true,
        hasAnsweredGraduation: true,
        hasEmail: true,
        hasAcceptedRules: false,
        hasHiddenProfilePrompt: false,
      }

    // Named, with the address on the MathComps organization's list, and never shown the rules:
    // preparing competitions is what carries them past the rest
    case 'prepares-competitions':
      return {
        hasUsername: true,
        hasAnsweredGraduation: false,
        hasEmail: true,
        hasAcceptedRules: false,
        hasHiddenProfilePrompt: false,
      }

    // Every other state is ready to enter
    case 'ready':
    case 'running':
    case 'expiring':
    case 'finished':
    case 'forfeited':
      return {
        hasUsername: true,
        hasAnsweredGraduation: true,
        hasEmail: true,
        hasAcceptedRules: true,
        hasHiddenProfilePrompt: false,
      }

    // Every state is handled above
    default:
      return assertNever(state)
  }
}
