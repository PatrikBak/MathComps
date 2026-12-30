import type { ReactNode } from 'react'

import { cn } from '@/components/shared/utils/css-utils'

import type { TurnRole } from './turn-role'

/**
 * The voice each role writes in: the examiner in the serif math voice, the student in sans.
 */
const VOICES: Record<TurnRole, string> = {
  examiner: 'math-typography math-conversation',
  candidate: 'text-sm leading-6',
}

/**
 * Props for the {@link TurnBody} component.
 */
type TurnBodyProps = {
  /** Who wrote the message. */
  role: TurnRole
  /** Whether the message is set in the tighter math spacing, for a short sample rather than a transcript. */
  compact?: boolean
  /** The rendered message. */
  children: ReactNode
}

/**
 * A message of a defense conversation, set in the voice of the role that wrote it.
 */
export function TurnBody({ role, compact = false, children }: TurnBodyProps) {
  // The message in its author's voice, breaking a word too long for its line
  return (
    <div className={cn('break-words', VOICES[role], compact && 'math-compact')}>{children}</div>
  )
}
