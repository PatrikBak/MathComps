'use client'

import { useTranslations } from 'next-intl'
import { type KeyboardEvent, type Ref, useId } from 'react'

import { FAILURE_CATEGORY_KEYS } from '@/components/features/defense/model/defense-feedback-options'
import type { DefenseReportCategory } from '@/components/features/defense/model/defense-types'
import {
  RichMathEditor,
  type RichMathEditorRef,
} from '@/components/shared/components/rich-math-editor/components/RichMathEditor'

import { useReviewNoteDraft } from '../hooks/use-review-note-draft'
import { NoteChoiceChip } from './NoteChoiceChip'
import { NoteChoiceRow } from './NoteChoiceRow'

/**
 * Every mark a note can carry: praise, then each failure in the order a conversation's author files them.
 *
 * The failures come from the author's own list rather than being written out again, which is what lets what a
 * reviewer concluded and what the author complained about be counted on one axis. It is keyed by every
 * category, so one left without a chip here fails the build, and only its keys are read. The words shown differ
 * from the author's, since theirs are written in their voice and read wrong on a note of one's own.
 */
const NOTE_MARKS: Record<DefenseReportCategory, unknown> = {
  praise: true,
  ...FAILURE_CATEGORY_KEYS,
}

/**
 * Every way a note can mark its reply, in the order the chips offer them: neither, then each mark.
 */
const NOTE_CATEGORIES = [null, ...(Object.keys(NOTE_MARKS) as DefenseReportCategory[])]

/**
 * The most characters a note may hold, which a remark about one reply stays well inside.
 */
const MAX_CHARACTERS_PER_NOTE = 1000

/**
 * Props for the {@link ReviewNoteComposer} component.
 */
type ReviewNoteComposerProps = {
  /** What the note says to begin with, empty for a new one. */
  initialContent?: string
  /** How it marks the reply to begin with. */
  initialCategory?: DefenseReportCategory | null
  /** Takes the note as written, reporting whether it landed. */
  onSubmit: (content: string, category: DefenseReportCategory | null) => Promise<boolean>
  /** Abandons it, when there is something to go back to. */
  onCancel?: () => void
  /** Handle onto the editor the note is written in. */
  editorRef?: Ref<RichMathEditorRef>
}

/**
 * Where a note gets written: the full editor, and how it marks the reply.
 *
 * The categories are radio inputs dressed as chips rather than a dropdown, for a reason beyond taste: a
 * dropdown's trigger is a button, and the keys that walk the list skip typing only inside real inputs, so
 * type-ahead in a dropdown would walk the reader off the conversation they are annotating. They stand above
 * the editor because below it they would sit past the control that files the note.
 *
 * A note is typically one line about one reply, so the editor stands short and carries only the entries that
 * note needs: maths to quote the step, emphasis to mark it. Uploading a file or an image belongs to a
 * conversation, not to a remark written about one. Filing it is the editor's own footer, which buys the same
 * ⌘/Ctrl+Enter a comment is sent with, and the X the revision is abandoned from.
 */
export function ReviewNoteComposer({
  initialContent = '',
  initialCategory = null,
  onSubmit,
  onCancel,
  editorRef,
}: ReviewNoteComposerProps) {
  // Notes copy
  const t = useTranslations('conversationReview.notes')

  // The name tying this composer's category chips into one radio group, kept off any other group on screen
  const categoryGroupName = useId()

  // The note being written
  const { content, setContent, category, setCategory, hasChanged, isSubmitting, submit } =
    useReviewNoteDraft(initialContent, initialCategory, onSubmit)

  /**
   * Swallows an Escape a new note holding something unsent would otherwise lose that note to: the key reaches
   * the dialog behind and closes the whole conversation with the text still in the box. A revision has its own
   * way out and marks the key handled before this, and an empty box has nothing to lose, so both pass through.
   *
   * @param event - The key press.
   */
  function swallowEscape(event: KeyboardEvent<HTMLDivElement>) {
    // Only the key that closes things, and only where something would go with it
    if (event.key !== 'Escape' || event.defaultPrevented || !hasChanged) return

    // Marked handled, which is what the dialog reads before closing on it
    event.preventDefault()
  }

  return (
    <div className="flex flex-col gap-2" onKeyDown={swallowEscape}>
      {/* The category chips: how the note marks its reply */}
      <NoteChoiceRow label={t('category')}>
        {NOTE_CATEGORIES.map((option) => (
          <NoteChoiceChip
            key={option ?? 'none'}
            groupName={categoryGroupName}
            label={option === null ? t('categoryNone') : t(`categories.${option}`)}
            isSelected={category === option}
            onSelect={() => setCategory(option)}
          />
        ))}
      </NoteChoiceRow>

      {/* The editor the note is written and filed in */}
      <RichMathEditor
        ref={editorRef}
        maxCharacters={MAX_CHARACTERS_PER_NOTE}
        value={content}
        onChange={setContent}
        placeholder={t('placeholder')}
        variant="card"
        minHeightPx={96}
        toolbar={{
          image: false,
          attachment: false,
          heading: false,
          quote: false,
          spoiler: false,
          link: false,
          emoji: false,
        }}
        className="max-w-none"
        onSend={submit}
        // Whether it says anything is the editor's own to judge; this is the rest of what the note needs. One
        // already on its way is not sendable again: the box holds what it holds until the write lands, so a
        // second ⌘/Ctrl+Enter behind the first would file the same note twice
        canSend={hasChanged && !isSubmitting}
        onCancel={onCancel}
        isLoading={isSubmitting}
      />
    </div>
  )
}
