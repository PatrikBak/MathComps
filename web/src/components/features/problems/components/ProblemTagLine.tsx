import { Eye } from 'lucide-react'
import { useLocale, useTranslations } from 'next-intl'
import type { ReactElement } from 'react'

import { cn } from '@/components/shared/utils/css-utils'
import { useFocusAfterPress } from '@/hooks/use-focus-after-press'
import { useKeyedState } from '@/hooks/use-keyed-state'

import type { TagDto } from '../types/problem-api-types'
import type { TagClickHandler } from '../types/problem-card-types'
import { sortTagsByCategory } from '../utils/tag-utils'
import Chip from './Chip'

/**
 * The props of {@link ProblemTagLine}.
 */
type ProblemTagLineProps = {
  /** The problem's tags. */
  tags: TagDto[]
  /** Whether technique tags show on every card. */
  areTechniquesGloballyVisible: boolean
  /** The slugs of the technique tags filtered on, which show even while techniques are hidden. */
  activeTechniqueFilterSlugs: Set<string>
  /** The slugs of the tags filtered on. */
  selectedTagSlugs: Set<string>
  /** {@link TagClickHandler}. */
  onTagClick: TagClickHandler
  /** What sits at the line's right end; undefined for nothing. */
  end: ReactElement | undefined
}

/**
 * A problem's tags, as chips filtering by them. While technique tags are hidden, the ones not filtered on stay
 * hidden behind a chip that reveals them on this card alone, until techniques are shown or hidden for every card.
 *
 * What ends the line keeps a column of its own beside the tags, level with their last row, and the tags wrap onto
 * further rows beside it. It drops to a row of its own under them, at the right, once the widest tag would not fit
 * beside it.
 */
export function ProblemTagLine({
  tags,
  areTechniquesGloballyVisible,
  activeTechniqueFilterSlugs,
  selectedTagSlugs,
  onTagClick,
  end,
}: ProblemTagLineProps) {
  // Problems library translations
  const tProblems = useTranslations('problems')

  // The locale the tags are sorted in
  const locale = useLocale()

  // Whether the reader revealed this card's techniques, which holds until techniques are shown or hidden everywhere
  const [isRevealedHere, setIsRevealedHere] = useKeyedState(areTechniquesGloballyVisible, false)

  // Whether every technique tag shows
  const areTechniquesShown = areTechniquesGloballyVisible || isRevealedHere

  // The focus handed from the chip revealing the techniques to the first technique it reveals
  const revealFocus = useFocusAfterPress()

  // A function which reveals this card's techniques
  const revealTechniques = () => {
    // The first technique to appear takes the focus
    revealFocus.notePress()

    // Revealed until techniques are shown or hidden for every card
    setIsRevealedHere(true)
  }

  // The tags that show: every tag but a technique, and the techniques once shown or filtered on
  const shownTags = sortTagsByCategory(tags, locale).filter(
    (tag) =>
      tag.tagType !== 'technique' || areTechniquesShown || activeTechniqueFilterSlugs.has(tag.slug)
  )

  // How many technique tags stay hidden
  const hiddenTechniqueCount = tags.length - shownTags.length

  // Nothing to show: no tag, no way to reveal one, nothing ending the line
  if (shownTags.length === 0 && hiddenTechniqueCount === 0 && end === undefined) {
    return null
  }

  // Whether any technique tag shows already
  const hasShownTechnique = shownTags.some((tag) => tag.tagType === 'technique')

  return (
    <div className="mt-3 flex flex-wrap items-baseline-last gap-x-3 gap-y-2">
      {/* The chips, wrapping onto as many rows as they need */}
      <div className="flex max-w-full flex-1 flex-wrap items-center gap-1.5">
        {/* The tags */}
        {shownTags.map((tag) => (
          <Chip
            key={tag.slug}
            // A technique appearing on the reveal takes the focus from the chip that revealed it
            ref={tag.tagType === 'technique' ? revealFocus.focusRef : undefined}
            onClick={(event) => onTagClick(tag, event)}
            isSelected={selectedTagSlugs.has(tag.slug)}
          >
            {tag.displayName}
          </Chip>
        ))}

        {/* The way to reveal the hidden techniques, counting them */}
        {hiddenTechniqueCount > 0 && (
          <Chip
            onClick={revealTechniques}
            className="bg-brand/fill text-foreground hover:bg-brand/fill-strong"
            title={tProblems('showHiddenTechniques')}
          >
            <span className="flex items-center gap-1.5">
              <Eye className="h-3.5 w-3.5" />
              <span>
                {hasShownTechnique ? tProblems('showMoreTechniques') : tProblems('showTechniques')}
              </span>
              <span
                className={cn(
                  'inline-flex h-4 w-4 items-center justify-center rounded-full',
                  'bg-brand/fill text-xs font-medium'
                )}
              >
                {hiddenTechniqueCount}
              </span>
            </span>
          </Chip>
        )}
      </div>

      {/* What ends the line */}
      {end !== undefined && <div className="ml-auto shrink-0">{end}</div>}
    </div>
  )
}
