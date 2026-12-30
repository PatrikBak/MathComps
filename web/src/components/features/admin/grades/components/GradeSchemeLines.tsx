'use client'

import { type LucideIcon, Minus, Pencil, Plus } from 'lucide-react'

import type { MarkdownLineChange } from '@/components/shared/components/rich-math-editor/utils/line-diff'
import {
  markRewordedLines,
  type ShownMarkdownLine,
} from '@/components/shared/components/rich-math-editor/utils/word-diff'
import { cn } from '@/components/shared/utils/css-utils'

import { changedLinesWithPartOpenings } from '../model/scheme-comparison'
import { EnglishText } from './EnglishText'

/**
 * How a line is drawn, by how it changed.
 */
type LineLook = {
  /** The element around the line, which says whether it came or went. */
  element: 'div' | 'ins' | 'del'
  /** The sign before the line; null for a line that stayed. */
  Sign: LucideIcon | null
  /** The classes of the whole row. */
  rowClass: string
  /** The classes of the line's text. */
  textClass: string
  /** The classes of the sign. */
  signClass: string
}

/** How the words a line lost are marked. A formula's inline blocks need the strikethrough of their own. */
const LOST_WORDS_CLASS =
  '[&_del]:rounded-sm [&_del]:bg-error/tint-strong [&_del]:text-foreground [&_del_.katex_.base]:line-through'

/** How the words a line gained are marked. */
const GAINED_WORDS_CLASS =
  '[&_ins]:rounded-sm [&_ins]:bg-success/tint-strong [&_ins]:text-foreground [&_ins]:no-underline'

/** How each kind of line is drawn. */
const LINE_LOOKS: Record<ShownMarkdownLine['kind'], LineLook> = {
  same: { element: 'div', Sign: null, rowClass: '', textClass: '', signClass: '' },
  added: {
    element: 'ins',
    Sign: Plus,
    rowClass: 'bg-success/tint',
    textClass: '',
    signClass: 'text-success-light',
  },
  removed: {
    element: 'del',
    Sign: Minus,
    rowClass: 'bg-error/tint',
    // A formula's inline blocks don't take the strikethrough from around them, so they get their own
    textClass: 'line-through opacity-dim [&_.katex_.base]:line-through',
    signClass: 'text-error-light',
  },
  merged: {
    element: 'div',
    Sign: Pencil,
    rowClass: 'bg-warning/tint',
    textClass: cn(LOST_WORDS_CLASS, GAINED_WORDS_CLASS),
    signClass: 'text-warning-light',
  },
}

/**
 * Props for the {@link GradeSchemeLines} component.
 */
type GradeSchemeLinesProps = {
  /** The lines of a marking scheme, each with how it changed. */
  lines: readonly MarkdownLineChange[]
  /** Whether only the changed lines are written, under the headings and lines they belong to. */
  changedOnly?: boolean
}

/**
 * A marking scheme written out line by line, with the lines it gained and lost marked, and the changed words marked in
 * the ones reworded.
 */
export function GradeSchemeLines({ lines, changedOnly = false }: GradeSchemeLinesProps) {
  // Every line, a reworded one written once
  const rewordedLines = markRewordedLines(lines)

  // The lines to draw
  const drawnLines = changedOnly ? changedLinesWithPartOpenings(rewordedLines) : rewordedLines

  return (
    <div className="flex flex-col gap-1">
      {drawnLines.map((line, index) => {
        // How the line is drawn
        const { element: Line, Sign, rowClass, textClass, signClass } = LINE_LOOKS[line.kind]

        // How deep the line is nested, which a line rendered alone would lose or read as code
        const indent = line.text.length - line.text.trimStart().length

        // How far one space of that nesting moves the line in
        const remPerSpace = 0.5

        return (
          // The sign keeps a column of its own, empty where the line stayed, so every text starts at one place
          <Line
            key={index}
            className={cn(
              'grid grid-cols-[1rem_minmax(0,1fr)] gap-x-2 rounded-sm px-1 py-0.5 no-underline',
              // A heading or a paragraph stands apart from the lines above it
              'has-[p]:mt-2 first:mt-0',
              rowClass
            )}
          >
            <span className={cn('flex h-5 items-center', signClass)}>
              {Sign !== null && <Sign size={12} aria-hidden />}
            </span>

            <div
              className={cn('[&_:is(ul,ol)]:my-0', textClass)}
              style={{ paddingLeft: `${indent * remPerSpace}rem` }}
            >
              <EnglishText content={line.text.trimStart()} />
            </div>
          </Line>
        )
      })}
    </div>
  )
}
