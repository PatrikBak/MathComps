'use client'

import { useMounted } from '@mantine/hooks'
import { useId, useState } from 'react'

import { useMinWidth } from '@/hooks/use-breakpoint'
import { useFittedRow } from '@/hooks/use-fitted-row'

import type { HarnessControl, HarnessRow } from './fitted-row-harness'
import { HARNESS_COPY, HARNESS_ROWS, ROW_GAP_PX, ROW_PADDING_PX } from './fitted-row-harness'

/** How wide each row starts out, in pixels, which is room for every control at either size. */
const START_WIDTH_PX = 360

/**
 * Props for the {@link FixedControl} component.
 */
type FixedControlProps = {
  /** The control's name, which is all it shows. */
  name: string
  /** The control's width, in pixels. */
  width: number
}

/**
 * A control exactly as wide as it is told, which a narrow row never squeezes.
 */
function FixedControl({ name, width }: FixedControlProps) {
  // The control, showing its name
  return (
    <button
      type="button"
      style={{ width }}
      className="h-8 shrink-0 overflow-hidden whitespace-nowrap rounded bg-foreground/10 text-xs"
    >
      {name}
    </button>
  )
}

/**
 * Props for the {@link FittedRowSection} component.
 */
type FittedRowSectionProps = {
  /** The row it shows. */
  row: HarnessRow
  /** Whether the viewport is at least `sm` wide, where every control takes its large width. */
  isWide: boolean
}

/**
 * One row of controls, as wide as its input says, holding the ones that fit and the menu while any is left off.
 */
function FittedRowSection({ row, isWide }: FittedRowSectionProps) {
  // How wide the row is, in pixels
  const [width, setWidth] = useState(START_WIDTH_PX)

  // The id tying the width input to its label
  const widthInputId = useId()

  // How many of the controls that can leave keep their place on the row
  const { attachRow, visibleCount } = useFittedRow<HTMLDivElement>({
    itemCount: row.controls.length,
    pinnedCount: row.pinnedCount,
    hasMenu: row.menu !== null,
  })

  // How many controls can leave the row
  const unpinnedCount = row.controls.length - row.pinnedCount

  // The controls standing on the row: the ones that keep their place, then the pinned ones
  const standing = [...row.controls.slice(0, visibleCount), ...row.controls.slice(unpinnedCount)]

  // The menu while any control is left off the row, nothing otherwise
  const standingMenu = visibleCount < unpinnedCount ? row.menu : null

  // A function which reads a control's width at the viewport's size
  const widthOf = (control: HarnessControl) => (isWide ? control.width.large : control.width.small)

  // The row's name, the input setting its width, then the row
  return (
    <section aria-label={row.title} className="space-y-2">
      <h2 className="font-semibold">{row.title}</h2>
      <div className="flex items-center gap-2 text-sm">
        <label htmlFor={widthInputId}>{HARNESS_COPY.width}</label>
        <input
          id={widthInputId}
          type="number"
          value={width}
          onChange={(event) => setWidth(Number(event.target.value))}
          className="w-24 rounded bg-foreground/5 px-2 py-1"
        />
      </div>
      <div
        ref={attachRow}
        role="group"
        aria-label={HARNESS_COPY.row}
        style={{ width, padding: ROW_PADDING_PX, columnGap: ROW_GAP_PX }}
        className="flex overflow-hidden rounded bg-foreground/5"
      >
        {standing.map((control) => (
          <FixedControl key={control.name} name={control.name} width={widthOf(control)} />
        ))}
        {standingMenu !== null && (
          <FixedControl name={standingMenu.name} width={widthOf(standingMenu)} />
        )}
      </div>
    </section>
  )
}

/**
 * Dev-only harness for {@link useFittedRow} on its own: a row whose last control is pinned, and a row with a menu
 * standing last while any control is left off it. Each row is as wide as its input says, and every control snaps to
 * a larger width at the `sm` breakpoint, never animating, since a control leaving the row mid-way would keep the
 * width it had then.
 */
export default function FittedRowPage() {
  // Whether the page has mounted in the browser
  const isMounted = useMounted()

  // Whether the viewport is at least `sm` wide
  const isWide = useMinWidth('sm')

  // Nothing before the page has mounted, so a width input only shows once typing in it moves its row
  if (!isMounted) return null

  // The rows, one above the other
  return (
    <div className="mx-auto max-w-3xl space-y-8 px-4 py-8">
      {HARNESS_ROWS.map((row) => (
        <FittedRowSection key={row.title} row={row} isWide={isWide} />
      ))}
    </div>
  )
}
