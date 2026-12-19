import { dataAttribute } from '@/components/shared/utils/dom-utils'

/**
 * The attribute a round's block in the list carries the round's slug under, so the block can be found among the
 * rest whether or not the round is open.
 */
export const ROUND_ATTRIBUTE = dataAttribute('data-round-slug')
