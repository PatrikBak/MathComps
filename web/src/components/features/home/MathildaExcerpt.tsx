import { useTranslations } from 'next-intl'

import type { TurnRole } from '@/components/domain/defense/turn-role'
import { TurnCard } from '@/components/domain/defense/TurnCard'
import { MathRendererClient } from '@/components/math/MathRendererClient'
import { SurfacePanel } from '@/components/shared/components/SurfacePanel'
import { MATHILDA_NAME } from '@/constants/mathilda'

/**
 * One message of the sample exchange: who speaks, and the key its body is written under.
 */
type ExcerptTurn = {
  /** Who authored the message. */
  role: TurnRole
  /** Translation key for the message body, under `home.mathilda.exchange`. */
  bodyKey: 'candidate' | 'examiner'
}

/**
 * The exchange in reading order: a claim, then the question it earns.
 */
const EXCERPT_TURNS: ExcerptTurn[] = [
  { role: 'candidate', bodyKey: 'candidate' },
  { role: 'examiner', bodyKey: 'examiner' },
]

/**
 * A sample defense, set in the same voices the real transcript uses: the student in a brand-tinted card,
 * Mathilda named beneath it.
 *
 * Its bodies are read raw, because a message holding LaTeX carries braces that ICU would otherwise parse
 * as its own argument placeholders.
 */
export function MathildaExcerpt() {
  // Copy for the exchange
  const t = useTranslations('home.mathilda.exchange')

  // Only Mathilda is named; the student's card is tinted, which already says whose turn it is
  const roleLabels: Record<TurnRole, string | null> = {
    examiner: MATHILDA_NAME,
    candidate: null,
  }

  return (
    <SurfacePanel radius="xl">
      {/* The problem being defended */}
      <div className="math-typography math-compact border-b border-foreground/10 p-3.5 text-muted-foreground sm:p-4">
        <MathRendererClient content={t.raw('statement') as string} />
      </div>

      {/* The exchange */}
      <div className="space-y-3 p-3.5 sm:p-4">
        {EXCERPT_TURNS.map((turn) => (
          <TurnCard key={turn.bodyKey} role={turn.role} label={roleLabels[turn.role]} compact>
            <MathRendererClient content={t.raw(turn.bodyKey) as string} />
          </TurnCard>
        ))}
      </div>
    </SurfacePanel>
  )
}
