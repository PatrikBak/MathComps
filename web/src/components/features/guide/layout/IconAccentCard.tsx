import type { LucideIcon } from 'lucide-react'
import React from 'react'

import { cn } from '@/components/shared/utils/css-utils'

import { GuideHeading } from './GuideHeading'

/**
 * The hue an icon-led card's icon is tinted in.
 */
type IconAccent = 'amber' | 'blue' | 'cyan' | 'emerald' | 'purple'

/** The tinted tile behind each accent's icon, the icon in the accent's lighter shade. */
const ICON_TILE_CLASS = {
  amber: 'bg-accent-amber/10 text-accent-amber-mid',
  blue: 'bg-accent-blue/10 text-accent-blue-mid',
  cyan: 'bg-accent-cyan/10 text-accent-cyan-mid',
  emerald: 'bg-accent-emerald/10 text-accent-emerald-mid',
  purple: 'bg-accent-purple/10 text-accent-purple-mid',
} satisfies Record<IconAccent, string>

/**
 * The visual treatment for one icon-led card: its lead icon and accent color.
 */
export type IconAccentMeta = {
  /** The card's lead icon. */
  icon: LucideIcon
  /** The card's accent color. */
  accent: IconAccent
}

/**
 * Props for the {@link IconAccentCard} component.
 */
type IconAccentCardProps = {
  /** The card's lead icon and accent color. */
  meta: IconAccentMeta
  /** Anchor id for in-page linking. */
  id: string
  /** Icon pixel size. */
  iconSize: number
  /** The card title, shown next to the icon. */
  title: React.ReactNode
  /** The card body beneath the title row. */
  children: React.ReactNode
}

/**
 * A bordered card led by an accent-tinted icon and a title, over arbitrary body content.
 */
export function IconAccentCard({ id, meta, iconSize, title, children }: IconAccentCardProps) {
  // The lead icon component
  const Icon = meta.icon

  // Lay out the accent header over the body
  return (
    <div id={id} className="rounded-xl border border-foreground/10 bg-surface/40 p-4 sm:p-5">
      {/* Icon + title row */}
      <div className="mb-3 flex items-center gap-3">
        <div className={cn('flex-shrink-0 p-2 sm:p-2.5 rounded-lg', ICON_TILE_CLASS[meta.accent])}>
          <Icon size={iconSize} />
        </div>
        <GuideHeading level="h4">{title}</GuideHeading>
      </div>
      {/* Body */}
      {children}
    </div>
  )
}
