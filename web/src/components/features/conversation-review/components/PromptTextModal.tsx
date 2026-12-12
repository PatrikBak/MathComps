'use client'

import { Modal } from '@/components/shared/components/Modal'
import { ScrollRegion } from '@/components/shared/components/ScrollRegion'

/**
 * Props for the {@link PromptTextModal} component.
 */
type PromptTextModalProps = {
  /** The name of what is being read. */
  title: string
  /** The text being read, uninterpolated; null while none is. */
  text: string | null
  /** Closes it. */
  onClose: () => void
}

/**
 * One piece of the examiner's instructions, read at full width.
 *
 * The templates are thousands of characters of instructions written as prose, and a side panel narrow enough
 * to break "examiner" across two lines is not somewhere they can be read. They keep their monospace and their
 * line breaks, because they carry placeholder syntax and dollar signs that markdown and maths rendering would
 * mangle rather than show, but at a size and a measure meant for reading rather than for glancing at.
 *
 * The text scrolls in a {@link ScrollRegion}. Hyphenation is off: the page turns it on for prose, and on a
 * template it would break words that have to be read exactly as they were written.
 */
export function PromptTextModal({ title, text, onClose }: PromptTextModalProps) {
  return (
    <Modal
      isOpen={text !== null}
      onClose={onClose}
      title={title}
      showCloseButton
      align="top"
      className="flex max-w-4xl flex-col sm:max-h-[85vh]"
    >
      {/* The template itself */}
      <ScrollRegion label={title} className="scrollbar-visible flex-1 rounded-lg bg-background p-4">
        <pre className="whitespace-pre-wrap hyphens-none font-mono text-sm leading-relaxed text-muted-foreground">
          {text}
        </pre>
      </ScrollRegion>
    </Modal>
  )
}
