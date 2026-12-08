import { MessageSquare, Users } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { preload } from 'react-dom'

import { CommentSection } from '@/components/features/comments/components/CommentSection'
import { DefenseChatTrigger } from '@/components/features/defense/components/DefenseChatTrigger'
import {
  type Document,
  type HandoutData,
  type HandoutImage,
  isEnvironmentBlock,
  type RawContentBlock,
} from '@/components/features/handouts/handout-content-types'
import {
  buildEnvironmentAnchorId,
  buildEnvironmentLabels,
  type HandoutsTranslator,
  listDocumentEnvironments,
  type SectionMetadata,
} from '@/components/features/handouts/handout-utils'
import { MathRendererClient } from '@/components/math/MathRendererClient'
import { inlineBlockToMathSource } from '@/components/math/utils/math-render'
import { ArticleSection } from '@/components/shared/components/ArticleSection'
import type {
  DisclosureAccent,
  DisclosurePanelProps,
} from '@/components/shared/components/DisclosurePanel'
import { ScrollToHashTarget } from '@/components/shared/components/ScrollToHashTarget'
import { assertNever } from '@/components/shared/utils/assert-never'
import { getProblemImageUrl } from '@/components/shared/utils/asset-urls'
import { ANCHORS, getLocalizedAnchor, type Locale } from '@/i18n/i18n'

import { CollapsibleCard } from './Cards'
import { renderBlocks, renderRawContentBlock } from './handout-content-renderer'
import { blockSequenceToMarkdown } from './handout-content-source'
import type { HandoutEnvironmentType } from './handout-content-types'
import { hasDefenseReference } from './handout-defense-content'
import { HandoutActions } from './HandoutActions'

/**
 * The kind a collapsible row under an environment is coloured by: the environment's own kind for its proof or
 * solution, or a hint or an answer, which look the same whatever environment they hang off.
 */
type DisclosureKind = HandoutEnvironmentType | 'hint' | 'answer'

/**
 * The colours of each kind of collapsible row.
 */
const DISCLOSURE_ACCENTS: Record<DisclosureKind, DisclosureAccent> = {
  theorem: {
    textColorClass: 'text-theorem-light',
    badge: { text: 'text-theorem-pale', bg: 'bg-theorem/tint', border: 'border-theorem-mid/edge' },
  },
  exercise: {
    textColorClass: 'text-exercise-light',
    badge: {
      text: 'text-exercise-pale',
      bg: 'bg-exercise/tint',
      border: 'border-exercise-mid/edge',
    },
  },
  example: {
    textColorClass: 'text-example-light',
    badge: { text: 'text-example-pale', bg: 'bg-example/tint', border: 'border-example-mid/edge' },
  },
  problem: {
    textColorClass: 'text-problem-light',
    badge: { text: 'text-problem-pale', bg: 'bg-problem/tint', border: 'border-problem-mid/edge' },
  },
  definition: {
    textColorClass: 'text-definition-light',
    badge: {
      text: 'text-definition-pale',
      bg: 'bg-definition/tint',
      border: 'border-definition-mid/edge',
    },
  },
  hint: {
    textColorClass: 'text-hint-light',
    badge: { text: 'text-hint-pale', bg: 'bg-hint/tint', border: 'border-hint-mid/edge' },
  },
  answer: {
    textColorClass: 'text-answer-light',
    badge: { text: 'text-answer-pale', bg: 'bg-answer/tint', border: 'border-answer-mid/edge' },
  },
}

/**
 * Props for the {@link HandoutDetail} component.
 */
type HandoutDetailProps = {
  /** The handout data */
  handout: HandoutData
  /** The authors of the handout */
  authors: string[]
  /** The slug for the handout */
  slug: string
  /** Permanent content ID (nanoid) */
  contentId: string
  /** PDF filename stem for R2 downloads, e.g. "fun-algebra.sk" */
  pdfFilenameStem: string
  /** Whether the handout's solutions, proofs and answers stay hidden */
  hideSolutionsAndProofs: boolean
  /** Metadata for each section in the handout */
  sectionMetadata: SectionMetadata[]
  /** The current locale */
  locale: Locale
}

/**
 * Renders the optional title of an environment block (e.g. theorem name,
 * definition concept) as a single math-aware string, matching how the
 * document title is rendered.
 *
 * @param title The optional inline title block, or null/undefined if absent.
 * @param locale The locale the handout is rendered in.
 * @returns The rendered React node, or null if no title was provided.
 */
function renderTitle(title: RawContentBlock | null | undefined, locale: Locale): React.ReactNode {
  // No title
  if (!title) return null

  // Reconstruct the raw source string so KaTeX sees the whole title at once
  const rawString = inlineBlockToMathSource(title, locale)
  if (!rawString) return null

  // Single MathRendererClient pass keeps text and math on the same baseline
  return <MathRendererClient content={rawString} />
}

/**
 * Renders the difficulty indicator for a problem as a superscript run of asterisks.
 *
 * @param difficulty The numeric difficulty rating; 0 means no stars are shown.
 * @returns A `<sup>` element with the stars, or null when difficulty is 0.
 */
function renderDifficultyStars(difficulty: number): React.ReactNode {
  // No stars
  if (difficulty === 0) return null

  // The stars, as a superscript
  return <sup className="text-problem-light">{'*'.repeat(difficulty)}</sup>
}

/**
 * Renders all sections of a handout {@link Document} as a sequence of
 * {@link ArticleSection} blocks, with each environment (theorem, exercise,
 * example, problem, definition) wrapped in a {@link CollapsibleCard} carrying
 * its proof / solution / hint disclosures. Environment numbers are tracked
 * per-type across the whole document.
 *
 * @param documentContent The parsed {@link Document} to render.
 * @param sectionMetadata Pre-computed per-section metadata (id, label, title, level).
 * @param imagesById Lookup map of {@link HandoutImage}s keyed by content ID.
 * @param t Translator bound to the handouts namespace.
 * @param imageMissingText Fallback text for missing images.
 * @param contentId The handout's content id.
 * @param hideSolutionsAndProofs Whether solutions, proofs and answers stay hidden.
 * @param locale The locale the handout is rendered in.
 * @returns The rendered document tree wrapped in a math-styled container.
 */
function renderDocumentSections(
  documentContent: Document,
  sectionMetadata: SectionMetadata[],
  imagesById: Record<string, HandoutImage>,
  t: HandoutsTranslator,
  imageMissingText: string,
  contentId: string,
  hideSolutionsAndProofs: boolean,
  locale: Locale
): React.ReactNode {
  // Translate the environment labels
  const localizedEnvironmentLabelByType = buildEnvironmentLabels(t)

  // The document-wide display number for every environment, computed once so the numbering rule lives in
  // exactly one place shared with the generated environment index. Keyed by the block itself rather than by its
  // id: the blocks come from this very document, so every one of them is in here, whatever its id says.
  const environmentNumbers = new Map(
    listDocumentEnvironments(documentContent).map((environment) => [
      environment.block,
      environment.number,
    ])
  )

  // Render each section
  const renderedSections = documentContent.sections.map((section, index) => {
    // Get pre-computed metadata for this section (guaranteed to exist at same index)
    const metadata = sectionMetadata[index]

    return (
      <ArticleSection
        key={`${metadata.label}-${section.title}`}
        id={metadata.id}
        number={metadata.label}
        title={section.title}
        titleContent={<MathRendererClient content={section.title} />}
      >
        {section.text.content.map((contentBlock, contentBlockIndex) => {
          if (isEnvironmentBlock(contentBlock)) {
            // The document-wide display number claimed for this environment.
            const environmentNumber = environmentNumbers.get(contentBlock)

            // The map holds every block of this document, so a miss means the walk stopped handing back the
            // document's own blocks — a broken invariant, and one worth failing on rather than numbering from zero.
            if (environmentNumber === undefined) {
              throw new Error(
                `[HandoutDetail] Environment block in "${section.title}" is absent from the document's environment list.`
              )
            }

            // Localized environment label, e.g. "Theorem" / "Definice" / "Úloha".
            const environmentBaseTitle = localizedEnvironmentLabelByType[contentBlock.type]

            // The optional inline name authored in TeX (e.g. \Definition{Aritmetický průměr}).
            const userProvidedTitle = renderTitle(contentBlock.title, locale)

            // Difficulty asterisks are problem-only (e.g. "Úloha 4**").
            const difficultyStars =
              contentBlock.type === 'problem'
                ? renderDifficultyStars(contentBlock.difficulty)
                : null

            // Defense-chat trigger, offered wherever there's a solution to defend. A handout that
            // withholds its solutions on the page gets one too: defending to Mathilda is the point
            // of withholding them. The reasoning she measures against never travels from here — she
            // reads it off the environment the target names — so only the statement the chat shows
            // alongside the conversation goes with it.
            const defenseTrigger = hasDefenseReference(contentBlock) ? (
              <DefenseChatTrigger
                problem={{
                  target: {
                    kind: 'handout',
                    environment: { handoutContentId: contentId, environmentId: contentBlock.id },
                  },
                  statement: blockSequenceToMarkdown(contentBlock.body),
                }}
              />
            ) : undefined

            // Composed card heading, e.g. "Theorem 3" or "Úloha 4**".
            const mainTitle = (
              <>
                {environmentBaseTitle} {environmentNumber}
                {difficultyStars}
              </>
            )

            // Subtitle badge: shown only when the author provided a title.
            const subtitleBadge = userProvidedTitle ? userProvidedTitle : undefined

            // The collapsible parts of the environment. Hiding leaves a problem with just its hints
            // and every other kind of environment with nothing.
            const disclosures: DisclosurePanelProps[] = []

            // The rows each kind of environment carries
            switch (contentBlock.type) {
              case 'definition':
                // Definitions are self-contained — no proof, solution, or hints.
                break
              case 'theorem':
                // The theorem's proof, when there is one and proofs show
                if (!hideSolutionsAndProofs && contentBlock.proof.length > 0) {
                  disclosures.push({
                    label: t('labels.proof'),
                    accent: DISCLOSURE_ACCENTS.theorem,
                    badgeContent: (
                      <span className="w-[8px] h-[8px] bg-current rounded-[2px]"></span>
                    ),
                    children: renderBlocks(contentBlock.proof, imagesById, imageMissingText),
                  })
                }
                break
              case 'exercise':
              case 'example':
                // The answer, when there is one and solutions show
                if (
                  !hideSolutionsAndProofs &&
                  contentBlock.answer &&
                  contentBlock.answer.length > 0
                ) {
                  disclosures.push({
                    label: t('labels.answer'),
                    accent: DISCLOSURE_ACCENTS.answer,
                    badgeContent: '=',
                    children: renderBlocks(contentBlock.answer, imagesById, imageMissingText),
                  })
                }

                // The solution, when there is one and solutions show
                if (!hideSolutionsAndProofs && contentBlock.solution.length > 0) {
                  disclosures.push({
                    label: t('labels.solution'),
                    accent: DISCLOSURE_ACCENTS[contentBlock.type],
                    badgeContent: '✓',
                    children: renderBlocks(contentBlock.solution, imagesById, imageMissingText),
                  })
                }
                break
              case 'problem':
                // A row per hint, shown even while solutions are hidden
                contentBlock.hints.forEach((hint, hintIndex) => {
                  disclosures.push({
                    label: t('labels.hint'),
                    accent: DISCLOSURE_ACCENTS.hint,
                    badgeContent: hintIndex + 1,
                    children: renderBlocks(hint, imagesById, imageMissingText),
                  })
                })

                // The answer, when there is one and solutions show
                if (
                  !hideSolutionsAndProofs &&
                  contentBlock.answer &&
                  contentBlock.answer.length > 0
                ) {
                  disclosures.push({
                    label: t('labels.answer'),
                    accent: DISCLOSURE_ACCENTS.answer,
                    badgeContent: '=',
                    children: renderBlocks(contentBlock.answer, imagesById, imageMissingText),
                  })
                }

                // The solution, when there is one and solutions show
                if (!hideSolutionsAndProofs && contentBlock.solution.length > 0) {
                  disclosures.push({
                    label: t('labels.solution'),
                    accent: DISCLOSURE_ACCENTS.problem,
                    badgeContent: '✓',
                    children: renderBlocks(contentBlock.solution, imagesById, imageMissingText),
                  })
                }
                break
              default:
                assertNever(contentBlock)
            }

            // The environment as a collapsible card, keyed by its permanent id and anchored by its name.
            return (
              <CollapsibleCard
                key={contentBlock.id}
                type={contentBlock.type}
                title={mainTitle}
                subtitle={subtitleBadge}
                id={buildEnvironmentAnchorId(contentBlock.slug)}
                disclosures={disclosures}
                headerAction={defenseTrigger}
              >
                {renderBlocks(contentBlock.body, imagesById, imageMissingText)}
              </CollapsibleCard>
            )
          }

          return (
            <div key={`${metadata.label}-block-${contentBlockIndex}`}>
              {renderRawContentBlock(contentBlock as RawContentBlock, imagesById, imageMissingText)}
            </div>
          )
        })}
      </ArticleSection>
    )
  })

  return <div className="math-typography math-prose">{renderedSections}</div>
}

/**
 * Renders the detailed view of a handout — title header, author chips, action
 * menu, all environment-aware document sections (via {@link renderDocumentSections}),
 * and the inline {@link CommentSection}.
 */
export default function HandoutDetail({
  handout,
  authors,
  sectionMetadata,
  contentId,
  pdfFilenameStem,
  hideSolutionsAndProofs,
  locale,
}: HandoutDetailProps) {
  // The translations objects
  const t = useTranslations('handouts')
  const tContent = useTranslations('ui.content')
  const imageMissingText = tContent('imageMissing')

  // The handout data
  const { document, images } = handout

  // Create images lookup map by their id
  const imagesById: Record<string, HandoutImage> = {}
  for (const image of images) imagesById[image.contentId] = image

  // Warm the browser cache for every handout image. Many figures live inside
  // collapsed proofs / solutions / hints and would otherwise only start fetching
  // the moment the user expands a card. preload() hoists <link rel="preload">
  // tags into <head>; running it here in the Server Component ships the hints
  // in the initial HTML so the browser fetches in parallel with rendering.
  images.forEach((image) => {
    preload(getProblemImageUrl(image.contentId, 'handouts'), {
      as: 'image',
    })
  })

  return (
    <>
      {/* Header */}
      <header className="lg:mb-12">
        <div className="mb-6">
          <h1 className="text-5xl sm:text-6xl lg:text-5xl font-bold text-foreground tracking-tight leading-tight">
            <MathRendererClient content={document.title || ''} />
          </h1>
        </div>

        {/* Metadata badges */}
        <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
          {/* Authors */}
          {authors.length > 0 && (
            <div className="inline-flex items-center gap-3 px-4 py-2 rounded-full bg-wash border border-hairline leading-5">
              <div className="flex items-center gap-2">
                <Users className="size-4 text-muted-foreground" aria-hidden />
                <span className="text-sm uppercase font-semibold text-muted-foreground">
                  {' '}
                  {authors.length > 1 ? t('labels.authors') : t('labels.author')}{' '}
                </span>
              </div>
              <span className="text-muted-foreground font-semi-bold text-sm">
                {' '}
                {authors.join(', ')}{' '}
              </span>
            </div>
          )}

          {/* Share / download actions — pills on sm+, three-dot dropdown on smaller screens */}
          <HandoutActions
            pdfFilenameStem={pdfFilenameStem}
            hideSolutionsAndProofs={hideSolutionsAndProofs}
          />
        </div>
      </header>

      {/* Math Sections */}
      {renderDocumentSections(
        document,
        sectionMetadata,
        imagesById,
        t,
        imageMissingText,
        contentId,
        hideSolutionsAndProofs,
        locale
      )}

      {/* Comments Section */}
      <ArticleSection
        icon={<MessageSquare size={28} />}
        title={t('labels.comments')}
        id={getLocalizedAnchor(ANCHORS.COMMENTS, locale)}
        className="mt-8 sm:mt-12 md:mt-16"
      >
        <CommentSection variant="inline" target={{ targetType: 'Handout', targetId: contentId }} />
      </ArticleSection>

      {/* Hash link landing */}
      <ScrollToHashTarget />
    </>
  )
}
