'use client'

import { RichMathEditorRenderer } from '@/components/shared/components/rich-math-editor/components/RichMathEditorRenderer'
import { cn } from '@/components/shared/utils/css-utils'

/**
 * Props for the {@link EnglishText} component.
 */
type EnglishTextProps = {
  /** The text, as markdown with math. */
  content: string
}

/**
 * A piece of what the AI wrote, which is in English whatever language the page is in.
 */
export function EnglishText({ content }: EnglishTextProps) {
  // The text marked as English
  return (
    <div
      lang="en"
      className={cn(
        'text-sm text-muted-foreground',
        // A list line which wraps stays clear of its bullet
        '[&_:is(ul,ol)]:list-outside [&_:is(ul,ol)]:pl-5'
      )}
    >
      <RichMathEditorRenderer content={content} />
    </div>
  )
}
