import { PROSE_LINK_CLASS } from '@/components/shared/components/ProseLink'
import { cn } from '@/components/shared/utils/css-utils'
import { WORD_JOINER } from '@/components/shared/utils/string-utils'

import { type ReasonOption } from './contact-reasons'
import ContactButton from './ContactButton'

/**
 * Props for {@link ProseContactLink}.
 */
type ProseContactLinkProps = {
  /** Reason to pre-select. */
  reason?: ReasonOption
  /** The link's visible text. */
  children: React.ReactNode
}

/**
 * The {@link ContactButton} styled as an inline prose link: a sentence-level mention that opens the
 * contact modal.
 *
 * A button lays out as an inline block, and WebKit lets a line break after one even before a full
 * stop or a comma. A word joiner after the button, inside a span that doesn't wrap, keeps whatever
 * punctuation follows on the link's line.
 */
export function ProseContactLink({ reason, children }: ProseContactLinkProps) {
  // The link, glued to the text right after it
  return (
    <span className="whitespace-nowrap">
      {/* The link, whose own words still wrap */}
      <ContactButton reason={reason} className={cn(PROSE_LINK_CLASS, 'whitespace-normal')}>
        {children}
      </ContactButton>

      {/* The glue to the following punctuation */}
      {WORD_JOINER}
    </span>
  )
}
