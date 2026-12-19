import { useDisclosure } from '@mantine/hooks'
import { Eye, EyeOff } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useMemo } from 'react'

import { ProblemRow } from '@/components/domain/problem/ProblemRow'
import { CommentModal } from '@/components/features/comments/components/CommentModal'
import { useCommentModal } from '@/components/features/comments/hooks/use-comment-modal'
import { DefenseChatModal } from '@/components/features/defense/components/DefenseChatModal'
import { RichMathEditorRenderer } from '@/components/shared/components/rich-math-editor/components/RichMathEditorRenderer'
import { cn } from '@/components/shared/utils/css-utils'
import { MATHILDA_NAME } from '@/constants/mathilda'
import { useProblem } from '@/stores/problem-store'

import { PROBLEM_CARD_HAS_DETAILS } from '../constants/problem-card-details'
import { PROBLEM_CARD_ATTRIBUTE } from '../constants/problem-list-attributes'
import type {
  AuthorClickHandler,
  ProblemCardView,
  TagClickHandler,
} from '../types/problem-card-types'
import { problemSourceName } from '../utils/problem-source-name'
import { ProblemAuthorCredit } from './ProblemAuthorCredit'
import { ProblemCardActions } from './ProblemCardActions'
import { ProblemCardCornerWord } from './ProblemCardCornerWord'
import { ProblemCardFrame, ProblemCardStatement } from './ProblemCardLayout'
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
 * with the ways to Mathilda and to its solution at their right end, and the row opening the problems similar to it.
 * A click on a tag or an author hands it to the filters.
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

  // Whether the chat with Mathilda about the problem is open, and the ways to open and close it
  const [isMathildaOpen, mathilda] = useDisclosure(false)

  // Whether the card carries its details in the view it is drawn in
  const hasDetails = PROBLEM_CARD_HAS_DETAILS[view]

  // The problem's authors, once it has loaded
  const authors = problem?.authors

  // The authors closing the statement, none in a compact card or for a problem nobody is credited with. Kept the same
  // element while nothing it shows changes, since a new one draws the whole statement again
  const authorCredit = useMemo(
    () =>
      hasDetails && authors !== undefined && authors.length > 0 ? (
        <ProblemAuthorCredit
          authors={authors}
          selectedAuthorSlugs={selectedAuthorSlugs}
          onAuthorClick={onAuthorClick}
        />
      ) : undefined,
    [hasDetails, authors, selectedAuthorSlugs, onAuthorClick]
  )

  // A problem still on its way has no card yet
  if (!problem) {
    return null
  }

  // Whether any similar problem was found
  const hasSimilarProblems = problem.similarProblems.length > 0

  // Whether the similar problems show: opened, on a card with room for them
  const areSimilarShown = hasDetails && isSimilarOpen

  // Whether the problem has a solution to open
  const hasSolution = problem.solutionMarkdown !== null

  // The words opening Mathilda, for a problem she takes, and the solution, for a problem with one; nothing for a
  // problem with neither
  const cornerWords =
    problem.isArguable || hasSolution ? (
      <div className="flex items-baseline gap-x-4">
        {/* Mathilda */}
        {problem.isArguable && (
          <ProblemCardCornerWord onClick={mathilda.open}>{MATHILDA_NAME}</ProblemCardCornerWord>
        )}

        {/* The solution */}
        {hasSolution && (
          <ProblemCardCornerWord onClick={() => onOpenSolution(problem.slug)}>
            {tProblems('solution')}
          </ProblemCardCornerWord>
        )}
      </div>
    ) : undefined

  return (
    // The card, stating which problem it is so it can be found among the rest
    <div {...PROBLEM_CARD_ATTRIBUTE.stamp(problem.slug)}>
      {/* The card itself */}
      <ProblemCardFrame
        view={view}
        as="article"
        className={cn(
          'transition-[border-color,opacity] duration-300',
          // Edged in the focus hue while its similar problems are open
          areSimilarShown && 'border-focus/edge',
          // Dimmed once marked as dealt with
          problem.marked && 'opacity-dim'
        )}
      >
        {/* Header: the problem's name, then what can be done to it */}
        <header className={cn(hasDetails && 'flex items-center gap-x-2 sm:gap-x-3')}>
          {/* The name, never under 13rem (or the room the menu leaves it on a narrower card), and up to its one line
              once every action stands */}
          <h2
            className={cn(
              'text-foreground hyphens-none',
              hasDetails && 'max-w-max flex-[1_0_min(13rem,100%_-_2.5rem)]'
            )}
          >
            <ProblemSourceTrail source={problem.source} />
          </h2>

          {/* What can be done to the problem, the actions without room folded into a menu */}
          {hasDetails && (
            <ProblemCardActions
              problem={problem}
              onOpenComments={commentModal.open}
              onSelectList={onSelectList}
            />
          )}
        </header>

        {/* Statement */}
        <ProblemCardStatement
          view={view}
          className="leading-relaxed text-muted-foreground text-[14px] sm:text-base"
        >
          <div className="math-typography math-trim-edges">
            <RichMathEditorRenderer
              content={problem.statementMarkdown}
              imageContext="problems"
              closing={authorCredit}
            />
          </div>
        </ProblemCardStatement>

        {/* Tags, and on their right the ways to Mathilda and to the solution */}
        {hasDetails && (
          <ProblemTagLine
            tags={problem.tags}
            areTechniquesGloballyVisible={areTechniquesGloballyVisible}
            activeTechniqueFilterSlugs={activeTechniqueFilterSlugs}
            selectedTagSlugs={selectedTagSlugs}
            onTagClick={onTagClick}
            end={cornerWords}
          />
        )}

        {/* Row opening the similar problems, pulled out by its padding so what it says starts on the statement's left
            edge */}
        {hasDetails && hasSimilarProblems && (
          <div className="-mx-3 mt-2 flex flex-wrap gap-1">
            <ProblemRow
              onClick={toggleSimilar}
              aria-expanded={isSimilarOpen}
              active={isSimilarOpen}
              label={tProblems('similarProblems')}
              icon={isSimilarOpen ? EyeOff : Eye}
              count={{ value: problem.similarProblems.length }}
            />
          </div>
        )}

        {/* Similar problems, once opened */}
        {areSimilarShown && <SimilarProblemView similarProblems={problem.similarProblems} />}
      </ProblemCardFrame>

      {/* Comments */}
      <CommentModal
        isOpen={commentModal.isOpen}
        onClose={commentModal.close}
        title={problemSourceName(problem.source)}
        target={{ targetType: 'Problem', targetId: problem.slug }}
      />

      {/* The chat with Mathilda, for a problem she takes */}
      {problem.isArguable && (
        <DefenseChatModal
          problem={{
            target: { kind: 'archive', problemId: problem.id },
            statement: problem.statementMarkdown,
          }}
          isOpen={isMathildaOpen}
          onClose={mathilda.close}
        />
      )}
    </div>
  )
}
