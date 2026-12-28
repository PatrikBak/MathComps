import { useTranslations } from 'next-intl'

import { ProseContactLink } from '@/components/features/contact/ProseContactLink'
import { PageHeader } from '@/components/shared/components/PageHeader'
import { ProseLink } from '@/components/shared/components/ProseLink'
import { MATIKA_CESKU_URL } from '@/constants/links'

/**
 * The header of the handouts list page: the title over an intro and a feedback invite.
 */
export function HandoutsHero() {
  // Handouts hero translations
  const t = useTranslations('handouts.hero')

  // Title over the intro paragraphs
  return (
    <PageHeader title={t('title')}>
      {/* Intro paragraph */}
      <p>
        {t.rich('body1', {
          // Link out to the circles' enrollment page
          link: (chunks) => (
            <ProseLink href={MATIKA_CESKU_URL} newTab>
              {chunks}
            </ProseLink>
          ),
        })}
      </p>

      {/* Feedback invite */}
      <p>
        {t.rich('outro', {
          // Link that opens the contact modal
          feedback: (chunks) => <ProseContactLink reason="feedback">{chunks}</ProseContactLink>,
        })}
      </p>
    </PageHeader>
  )
}
