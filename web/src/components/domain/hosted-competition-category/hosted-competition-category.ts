/**
 * The levels a hosted competition runs at, easiest first. Each is a difficulty a student picks, not a bucket they are put in.
 */
export const HOSTED_COMPETITION_CATEGORIES = ['elementary', 'intermediate', 'advanced'] as const

/**
 * Which level a competition runs at.
 */
export type HostedCompetitionCategory = (typeof HOSTED_COMPETITION_CATEGORIES)[number]
