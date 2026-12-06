import { useTranslations } from 'next-intl'

import { Eyebrow } from '@/components/shared/components/Eyebrow'
import { ROUTES } from '@/i18n/i18n'

import { type NewsCategory } from './types'

/** The text colour of each news category. */
const CATEGORY_TEXT_CLASS = {
  archive: 'text-news-archive-mid',
  handouts: 'text-news-handouts-mid',
  competitions: 'text-news-competitions-mid',
  development: 'text-news-development-mid',
  misc: 'text-news-misc-mid',
} satisfies Record<NewsCategory, string>

/**
 * Props for the {@link NewsCategoryBadge} component.
 */
type NewsCategoryBadgeProps = {
  /** The category of the news article */
  category: NewsCategory
}

/**
 * Category label for a news article, styled as a small colored eyebrow.
 * Links to the category-filtered news list.
 */
export function NewsCategoryBadge({ category }: NewsCategoryBadgeProps) {
  // Translations for category labels
  const t = useTranslations('news.categories')

  // Get the href for the category which will filter the news list
  const href = `${ROUTES.NEWS}?category=${category}`

  // A colored eyebrow link (the primitive owns the focus ring + tap area)
  return (
    <Eyebrow href={href} className={CATEGORY_TEXT_CLASS[category]}>
      {t(category)}
    </Eyebrow>
  )
}
