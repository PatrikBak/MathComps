'use client'

import { Lightbulb } from 'lucide-react'
import { useTranslations } from 'next-intl'

import { Button } from '@/components/shared/components/Button'

import type { DefenseHint } from '../model/defense-types'

/**
 * The copy keys a hint slot reads.
 */
type SlotCopy = {
  /** The key of the sentence on the slot. */
  label: string
  /** The key of the fuller line the slot shows on hover. */
  title: string
}

/**
 * The copy of the slot by what a hint costs, the sentence naming the cost where there is one.
 */
const SLOT_COPY = {
  free: { label: 'label', title: 'title' },
  costsPoints: { label: 'labelCostsPoints', title: 'titleCostsPoints' },
} as const satisfies Record<Exclude<DefenseHint, 'unavailable'>, SlotCopy>

/**
 * Props for the {@link DefenseHintSlot}.
 */
type DefenseHintSlotProps = {
  /** Whether the student can ask for a hint now and what one costs. */
  hint: DefenseHint
  /** Asks the examiner for a hint. */
  onAsk: () => void
}

/**
 * The way to ask Mathilda for a hint: a dashed slot shaped like the student's next turn, saying in one sentence what a
 * press asks for. One press asks for it, with nothing typed. Where a hint costs the student points, the sentence
 * says so. Gone once there is nothing to ask for.
 */
export function DefenseHintSlot({ hint, onAsk }: DefenseHintSlotProps) {
  // Copy for the hint
  const t = useTranslations('defense.hint')

  // Nothing to ask for once Mathilda's last reply ended the conversation
  if (hint === 'unavailable') {
    return null
  }

  // The slot's copy for what this hint costs
  const copy = SLOT_COPY[hint]

  // The slot
  return (
    <Button
      variant="outline"
      size="sm"
      fullWidth
      title={t(copy.title)}
      onClick={onAsk}
      className="justify-start border-dashed border-brand/edge-strong bg-brand/wash px-3.5 font-normal text-muted-foreground hover:border-brand/edge-strong hover:bg-brand/tint hover:text-foreground"
    >
      <Lightbulb size={14} className="shrink-0" aria-hidden="true" />
      <span className="text-left">{t(copy.label)}</span>
    </Button>
  )
}
