'use client'

import type { FocusEvent, ReactNode } from 'react'
import { useImperativeHandle, useMemo } from 'react'

import { cn } from '@/components/shared/utils/css-utils'

import { useEditorKeyboard } from '../hooks/use-editor-keyboard'
import { useEditorText } from '../hooks/use-editor-text'
import { useEditorUploads } from '../hooks/use-editor-uploads'
import { useExpandedEditor } from '../hooks/use-expanded-editor'
import { RichMathEditorFooter } from './RichMathEditorFooter'
import { RichMathEditorFrame } from './RichMathEditorFrame'
import { RichMathEditorExpandedModal } from './RichMathEditorModal'
import { RichMathEditorPane } from './RichMathEditorPane'
import { type NumberReferenceRenderer } from './RichMathEditorRenderer'

/**
 * Visual variants for the {@link RichMathEditor}, each a fill, or none, for the frame its parts sit in.
 * - 'card': a card-style fill
 * - 'inline': no fill of its own, the page showing through
 */
export type RichMathEditorVariant = 'card' | 'inline'

/**
 * A toolbar entry that can be shown or hidden per editor instance.
 */
export type ToolbarItem =
  | 'bold'
  | 'italic'
  | 'inlineMath'
  | 'blockMath'
  | 'symbols'
  | 'numberedList'
  | 'bulletList'
  | 'quote'
  | 'heading'
  | 'link'
  | 'spoiler'
  | 'attachment'
  | 'image'
  | 'emoji'

/**
 * Which toolbar entries an editor shows: every entry is on unless set to `false`.
 */
export type ToolbarConfig = Partial<Record<ToolbarItem, boolean>>

/**
 * Whether a toolbar entry is shown under a config.
 *
 * @param config - The editor's toolbar config, if any.
 * @param item - The entry to check.
 *
 * @returns Whether the entry is shown.
 */
export function showsToolbarItem(config: ToolbarConfig | undefined, item: ToolbarItem): boolean {
  // An omitted entry is on
  return config?.[item] ?? true
}

/**
 * Handle exposed by the {@link RichMathEditor} component.
 */
export type RichMathEditorRef = {
  /** Puts the cursor in the editor. */
  focus: () => void
  /** Closes the expanded view, where it is open over the editor. */
  collapse: () => void
}

/**
 * Props for the {@link RichMathEditor} component.
 */
type RichMathEditorProps = {
  /** Visual variant of the editor */
  variant?: RichMathEditorVariant
  /** Which toolbar entries to show */
  toolbar?: ToolbarConfig
  /** The editor's minimum height in px */
  minHeightPx?: number
  /**
   * The editor's height in px, where its surface gives it a fixed room, which the editor follows and is not dragged
   * out of. The text fills only a frame of fixed height, so a minimum height alone leaves it at its own least height
   * inside a tall frame
   */
  heightPx?: number
  /** The most characters the content may hold, or null for no limit */
  maxCharacters: number | null
  /** Current text value */
  value: string
  /** Callback when the text changes */
  onChange: (value: string) => void
  /** Callback when focus leaves the inline editor, its toolbar and footer included */
  onBlur?: () => void
  /** The id of the text field */
  id?: string
  /** Placeholder text */
  placeholder?: string
  /** Whether the text takes the cursor as the editor appears */
  takesCursor?: boolean
  /** Additional className for the wrapper */
  className?: string
  /** Sends the draft, from the send button or ⌘/Ctrl+Enter; the button shows only where this is given */
  onSend?: () => void
  /**
   * Whether the surface allows a send now; the editor's own validity and a send in flight gate on top
   * of it
   */
  canSend?: boolean
  /** Cancels the editor, from the cancel button beside the send or from Escape */
  onCancel?: () => void
  /** Callback that stops the in-flight submit */
  onStop?: () => void
  /** Whether the editor is its expanded view alone, open from the start, with no inline one under it */
  expandedOnly?: boolean
  /** Whether the editor is in a loading state (e.g. sending) */
  isLoading?: boolean
  /** What the surface using the editor counts of its own */
  footerMeta?: ReactNode
  /** Controls the surface adds of its own, at the start of the footer, the expanded view's included */
  footerTools?: ReactNode
  /** What a `#N` in the preview is drawn as */
  renderNumberReference?: NumberReferenceRenderer
  /** Handle onto the editor's imperative controls */
  ref?: React.Ref<RichMathEditorRef>
}

/**
 * A Markdown editor for writing with math, with a preview of what the text renders as: in place of the
 * text, or beside it in an expanded view.
 */
export function RichMathEditor({
  variant = 'card',
  toolbar,
  minHeightPx = 200,
  heightPx,
  maxCharacters,
  value,
  onChange,
  onBlur,
  id,
  placeholder = '',
  takesCursor = false,
  className,
  onSend,
  canSend = true,
  onCancel,
  onStop,
  expandedOnly = false,
  isLoading = false,
  footerMeta,
  footerTools,
  renderNumberReference,
  ref,
}: RichMathEditorProps) {
  // The limits the text is held to, the same object until a limit changes
  const config = useMemo(() => ({ maxCharacters }), [maxCharacters])

  // The text, what it measures up to and the edits it takes. No send may go while one is on its way
  const text = useEditorText({ value, onChange, canSend: canSend && !isLoading, config })

  // The keys the text answers
  const { handleKeyDown } = useEditorKeyboard({ text, onSend, onCancel })

  // The ways content other than typing reaches the text, taking only the files its toolbar offers
  const uploads = useEditorUploads({
    text,
    allowImageUpload: showsToolbarItem(toolbar, 'image'),
    allowAttachmentUpload: showsToolbarItem(toolbar, 'attachment'),
  })

  // The expanded view
  const expanded = useExpandedEditor({ text, expandedOnly, onSend, onCancel })

  // Hand the caller the cursor on demand, takesCursor only offering it at mount, and the expanded view's closing
  useImperativeHandle(
    ref,
    () => ({ focus: () => text.textareaRef.current?.focus(), collapse: expanded.close }),
    [text.textareaRef, expanded.close]
  )

  /**
   * A function which reports focus leaving the inline editor. Focus moving from the text field to a
   * toolbar button is still inside it, so only focus landing outside counts.
   *
   * @param event - The focus leaving one of the inline editor's parts.
   */
  const handleBlur = (event: FocusEvent<HTMLDivElement>) => {
    // Focus still somewhere inside the inline editor
    if (event.currentTarget.contains(event.relatedTarget)) return

    // Focus has left the inline editor
    onBlur?.()
  }

  // The inline editor, and the expanded view it opens into
  return (
    <>
      {/* The inline editor, absent where the expanded view is the whole editor */}
      {!expanded.isOnlyEditor && (
        <div className={cn('flex-1 flex flex-col w-full max-w-4xl', className)} onBlur={handleBlur}>
          <RichMathEditorFrame
            variant={variant}
            minHeightPx={minHeightPx}
            heightPx={heightPx}
            opensTall={false}
            resizeRatio={1}
          >
            {/* Toolbar and text */}
            <RichMathEditorPane
              text={text}
              uploads={uploads}
              toolbarConfig={toolbar}
              id={id}
              placeholder={placeholder}
              takesCursor={takesCursor}
              onKeyDown={handleKeyDown}
              canPreview
              renderNumberReference={renderNumberReference}
              onExpand={expanded.open}
            />

            {/* Footer bar */}
            <RichMathEditorFooter
              state={text.state}
              escapeCancels
              meta={footerMeta}
              tools={footerTools}
              onSend={onSend}
              onCancel={onCancel}
              onStop={onStop}
              isSendable={text.isSendable}
              isLoading={isLoading}
            />
          </RichMathEditorFrame>
        </div>
      )}

      {/* The expanded view, mounted throughout so it can say when it has closed */}
      <RichMathEditorExpandedModal
        expanded={expanded}
        // The dialog hands focus back to what had it before it opened, which can be the toolbar's expand
        // control, so the editor has to ask for the cursor itself once its own textarea is the one on screen
        // again
        onClosed={() => text.textareaRef.current?.focus()}
        text={text}
        uploads={uploads}
        toolbarConfig={toolbar}
        placeholder={placeholder}
        renderNumberReference={renderNumberReference}
        onStop={onStop}
        isLoading={isLoading}
        footerMeta={footerMeta}
        footerTools={footerTools}
      />
    </>
  )
}
