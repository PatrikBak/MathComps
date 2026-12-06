import type { ReactElement } from 'react'

import {
  type ButtonElementProps,
  type LinkElementProps,
  LinkOrButton,
} from '@/components/shared/components/LinkOrButton'
import { cn } from '@/components/shared/utils/css-utils'
import { WORD_JOINER } from '@/components/shared/utils/string-utils'

/**
 * How a link in a sentence reads: always underlined, so it doesn't rely on color alone to read as a link.
 */
const PROSE_LINK_CLASS = 'font-medium text-link underline underline-offset-2 hover:text-link-hover'

/**
 * Props of a {@link ProseLink} with somewhere to go: anything a link takes but `className`, since the prose look
 * is fixed.
 */
type ProseLinkElementProps = Omit<LinkElementProps, 'className'>

/**
 * Props of a {@link ProseLink} that acts on the page: anything a button takes but `className`, since the prose
 * look is fixed.
 */
type ProseButtonElementProps = Omit<ButtonElementProps, 'className'>

/**
 * An inline text link inside a sentence of prose.
 */
export function ProseLink(props: ProseLinkElementProps): ReactElement
/**
 * A button inside a sentence of prose, reading as a link.
 */
export function ProseLink(props: ProseButtonElementProps): ReactElement
export function ProseLink(props: ProseLinkElementProps | ProseButtonElementProps) {
  // Somewhere to go: a link, which sits in the sentence like any word
  if ('href' in props) {
    return <LinkOrButton {...props} className={PROSE_LINK_CLASS} />
  }

  // Acting on the page: a button, which lays out as an inline block, and WebKit lets a line break after one
  // even before a full stop or a comma. A word joiner after it, inside a span that doesn't wrap, keeps
  // whatever punctuation follows on its line, while its own words still wrap.
  return (
    <span className="whitespace-nowrap">
      <LinkOrButton {...props} className={cn(PROSE_LINK_CLASS, 'whitespace-normal')} />
      {WORD_JOINER}
    </span>
  )
}
