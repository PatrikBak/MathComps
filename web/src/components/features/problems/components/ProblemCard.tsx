import { useDisclosure } from '@mantine/hooks'
import { Eye, EyeOff } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useMemo } from 'react'

import { PROBLEM_ROW_CLASS, ProblemRowLabel } from '@/components/domain/problem/ProblemRow'
import { CommentModal } from '@/components/features/comments/components/CommentModal'
import { useCommentModal } from '@/components/features/comments/hooks/use-comment-modal'
import { FOCUS_RING_CLASS } from '@/components/shared/components/Button'
import { RichMathEditorRenderer } from '@/components/shared/components/rich-math-editor/components/RichMathEditorRenderer'
import { SurfacePanel } from '@/components/shared/components/SurfacePanel'
import { cn } from '@/components/shared/utils/css-utils'
import { useProblem } from '@/stores/problem-store'

import { PROBLEM_CARD_LAYOUTS } from '../constants/problem-card-layouts'
import { PROBLEM_CARD_ATTRIBUTE } from '../constants/problem-list-attributes'
import type {
  AuthorClickHandler,
  ProblemCardView,
  TagClickHandler,
} from '../types/problem-card-types'
import { problemSourceName } from '../utils/problem-source-name'
import { ProblemAuthorCredit } from './ProblemAuthorCredit'
import { ProblemCardActions } from './ProblemCardActions'
import { ProblemSourceTrail } from './ProblemSourceTrail'
import { ProblemTagLine } from './ProblemTagLine'
import { SimilarProblemView } from './SimilarProblemView'

/**
 * Props for the {@link ProblemCard} component.
 */
export type ProblemCardProps = {
  /** The slug of the problem the card shows. */
  problemSlug: string
  /** How the card is drawn. */
  view: ProblemCardView
  /** Whether technique tags show on every card. */
  areTechniquesGloballyVisible: boolean
  /** {@link TagClickHandler}. */
  onTagClick: TagClickHandler
  /** The slugs of the tags filtered on. */
  selectedTagSlugs: Set<string>
  /** The slugs of the technique tags filtered on, which show even while techniques are hidden. */
  activeTechniqueFilterSlugs: Set<string>
  /** {@link AuthorClickHandler}. */
  onAuthorClick: AuthorClickHandler
  /** The slugs of the authors filtered on. */
  selectedAuthorSlugs: Set<string>
  /** Shows the problems of one of the reader's lists, by the list's content id. */
  onSelectList: (contentId: string) => void
  /** Opens the solution of a problem, by the problem's slug. */
  onOpenSolution: (problemSlug: string) => void
}

/**
 * A problem's card in the library: its name, what can be done to it, the statement closed by its authors, its tags
 * with the way to its solution at their right end, and the row opening the problems similar to it. A click on a tag
 * or an author hands it to the filters.
 *
 * Drawn compact, the card keeps only the problem's name and the statement.
 */
export function ProblemCard({
  problemSlug,
  view,
  areTechniquesGloballyVisible,
  onTagClick,
  selectedTagSlugs,
  activeTechniqueFilterSlugs,
  onAuthorClick,
  selectedAuthorSlugs,
  onSelectList,
  onOpenSolution,
}: ProblemCardProps) {
  // The problem, once it has loaded
  const problem = useProblem(problemSlug)

  // Problems library translations
  const tProblems = useTranslations('problems')

  // Whether the reader opened the similar problems under the statement, and the function opening or closing them
  const [isSimilarOpen, { toggle: toggleSimilar }] = useDisclosure(false)

  // The problem's comments modal
  const commentModal = useCommentModal({ targetType: 'Problem', targetId: problemSlug })

  // How the card is laid out in the view it is drawn in
  const layout = PROBLEM_CARD_LAYOUTS[view]

  // The problem's authors, once it has loaded
  const authors = problem?.authors

  // The authors closing the statement, none in a compact card or for a problem nobody is credited with. Kept the same
  // element while nothing it shows changes, since a new one draws the whole statement again
  const authorCredit = useMemo(
    () =>
      layout.hasDetails && authors !== undefined && authors.length > 0 ? (
        <ProblemAuthorCredit
          authors={authors}
          selectedAuthorSlugs={selectedAuthorSlugs}
          onAuthorClick={onAuthorClick}
        />
      ) : undefined,
    [layout.hasDetails, authors, selectedAuthorSlugs, onAuthorClick]
  )

  // A problem still on its way has no card yet
  if (!problem) {
    return null
  }

  // Whether any similar problem was found
  const hasSimilarProblems = problem.similarProblems.length > 0

  // Whether the similar problems show: opened, on a card with room for them
  const areSimilarShown = layout.hasDetails && isSimilarOpen

  // The button opening the problem's solution, for a problem with one
  const solutionButton =
    problem.solutionMarkdown !== null ? (
      <button
        type="button"
        onClick={() => onOpenSolution(problem.slug)}
        className={cn(
          'whitespace-nowrap rounded-sm text-[11px] font-semibold uppercase sm:text-[11.5px]',
          'tracking-[0.14em] text-muted-foreground transition-colors hover:text-foreground',
          // Pulled out by the spacing after its last letter, so that letter ends on the statement's right edge
          '-mr-[0.14em]',
          FOCUS_RING_CLASS
        )}
      >
        {tProblems('solution')}
      </button>
    ) : undefined

  return (
    // The card, stating which problem it is so it can be found among the rest
    <div {...PROBLEM_CARD_ATTRIBUTE.stamp(problem.slug)}>
      {/* The card itself */}
      <SurfacePanel
        as="article"
        radius="xl"
        className={cn(
          'transition-[border-color,opacity] duration-300',
          layout.paddingClass,
          // Edged in the focus hue while its similar problems are open
          areSimilarShown && 'border-focus/40',
          // Dimmed once marked as dealt with
          problem.marked && 'opacity-50'
        )}
      >
        {/* Header: the problem's name, then what can be done to it */}
        <header className={cn(layout.hasDetails && 'flex items-center gap-x-2 sm:gap-x-3')}>
          {/* The name, never under 13rem (or the room the menu leaves it on a narrower card), and up to its one line
              once every action stands */}
          <h2
            className={cn(
              'text-foreground hyphens-none',
              layout.hasDetails && 'max-w-max flex-[1_0_min(13rem,100%_-_2.5rem)]'
            )}
          >
            <ProblemSourceTrail source={problem.source} />
          </h2>

          {/* What can be done to the problem, the actions without room folded into a menu */}
          {layout.hasDetails && (
            <ProblemCardActions
              problem={problem}
              onOpenComments={commentModal.open}
              onSelectList={onSelectList}
            />
          )}
        </header>

        {/* Statement */}
        <div
          className={cn(
            'leading-relaxed text-muted-foreground text-[14px] sm:text-base',
            layout.statementGapClass
          )}
        >
          <div className="math-typography math-trim-edges">
            <RichMathEditorRenderer
              content={problem.statementMarkdown}
              imageContext="problems"
              closing={authorCredit}
            />
          </div>
        </div>

        {/* Tags, and on their right the solution */}
        {layout.hasDetails && (
          <ProblemTagLine
            tags={problem.tags}
            areTechniquesGloballyVisible={areTechniquesGloballyVisible}
            activeTechniqueFilterSlugs={activeTechniqueFilterSlugs}
            selectedTagSlugs={selectedTagSlugs}
            onTagClick={onTagClick}
            end={solutionButton}
          />
        )}

        {/* Row opening the similar problems, pulled out by its padding so what it says starts on the statement's left
            edge */}
        {layout.hasDetails && hasSimilarProblems && (
          <div className="-mx-3 mt-2 flex flex-wrap gap-1">
            <button
              type="button"
              onClick={toggleSimilar}
              aria-expanded={isSimilarOpen}
              className={cn(PROBLEM_ROW_CLASS, isSimilarOpen && 'bg-foreground/5')}
            >
              <ProblemRowLabel
                label={tProblems('similarProblems')}
                icon={isSimilarOpen ? EyeOff : Eye}
                count={{ value: problem.similarProblems.length }}
              />
            </button>
          </div>
        )}

        {/* Similar problems, once opened */}
        {areSimilarShown && <SimilarProblemView similarProblems={problem.similarProblems} />}
      </SurfacePanel>

      {/* Comments */}
      <CommentModal
        isOpen={commentModal.isOpen}
        onClose={commentModal.close}
        title={problemSourceName(problem.source)}
        target={{ targetType: 'Problem', targetId: problem.slug }}
      />
    </div>
  )
}
