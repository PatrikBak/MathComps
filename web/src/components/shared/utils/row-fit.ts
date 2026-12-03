/**
 * How far a run of controls may pass its room and still fit, in pixels. A browser lays a row out in fractions of a
 * pixel, so under some zooms the widths it reports for a row's controls sum to a few hundredths more than a room laid
 * out exactly as wide as them. A run passing its room by less than this clips unseen.
 */
const SUBPIXEL_TOLERANCE_PX = 0.5

/**
 * What a row of controls has measured of itself.
 */
export type RowMeasures = {
  /** The width the row has for its controls. */
  room: number
  /** The space the row keeps between neighbouring controls. */
  gap: number
  /**
   * Each control's width, in the controls' order, then the menu's for a row with one, each unknown until it stood on
   * the row.
   */
  widths: (number | undefined)[]
}

/**
 * How many controls a row has, how many at its end are pinned, and whether a menu joins them.
 */
export type RowControls = {
  /** How many controls there are. */
  itemCount: number
  /** How many controls at the end stay on the row however narrow it gets. */
  pinnedCount: number
  /** Whether a menu stands last on the row while any control is left off it. */
  hasMenu: boolean
}

/**
 * Which of a row's controls are on screen.
 */
export type DrawnRowControls = RowControls & {
  /** How many of the controls that can leave the row stand on it, counted from the first, before the pinned ones. */
  visibleCount: number
}

/**
 * Places the widths measured of the controls on screen among all of a row's controls, each control off screen
 * keeping the width it had the last time it stood on the row. Once a control on screen measures otherwise than it
 * last did, as all of them can when the page meets a breakpoint, the widths of the ones off screen are unknown
 * again. The row's menu counts as one more control, after the pinned ones.
 *
 * @param drawnWidths - The widths of the controls on screen, in the order they stand.
 * @param drawn - Which controls are on screen.
 * @param lastWidths - Every control's width as last measured, null before the row measured anything.
 * @returns Every control's width, in the controls' order, unknown for one that never stood on the row.
 */
export function placeRowWidths(
  drawnWidths: number[],
  drawn: DrawnRowControls,
  lastWidths: (number | undefined)[] | null
): (number | undefined)[] {
  // Each drawn control's place among all the controls: the ones that can leave first, then the pinned ones, then the
  // menu
  const placeOf = (index: number) =>
    index < drawn.visibleCount
      ? index
      : drawn.itemCount - drawn.pinnedCount + (index - drawn.visibleCount)

  // How wide each control on screen is, by its place among all the controls
  const widthsByPlace = new Map(drawnWidths.map((width, index) => [placeOf(index), width]))

  // Whether a control on screen measures otherwise than it last did
  const hasResized = [...widthsByPlace].some(([place, width]) => {
    // Its width the last time it stood on the row
    const lastWidth = lastWidths?.[place]

    // Measured before, and differently
    return lastWidth !== undefined && lastWidth !== width
  })

  // The ones on screen in their places, and the last known width of each control off it while nothing resized
  return Array.from(
    { length: drawn.itemCount + (drawn.hasMenu ? 1 : 0) },
    (_unused, place) => widthsByPlace.get(place) ?? (hasResized ? undefined : lastWidths?.[place])
  )
}

/**
 * Whether two measurings of a row found the same.
 *
 * @param first - One measuring.
 * @param second - Another measuring of the same row.
 * @returns Whether every width, the room and the gap agree.
 */
export function areRowMeasuresEqual(first: RowMeasures, second: RowMeasures): boolean {
  // Two lists of widths agreeing at every place
  const sameWidths = (one: (number | undefined)[], other: (number | undefined)[]) =>
    one.length === other.length && one.every((width, index) => width === other[index])

  // The room, the gap, and the widths
  return (
    first.room === second.room &&
    first.gap === second.gap &&
    sameWidths(first.widths, second.widths)
  )
}

/**
 * Counts how many controls fit side by side, from the first.
 *
 * @param widths - The controls' widths, in their order.
 * @param gap - The space kept between neighbouring controls.
 * @param room - The width they have.
 * @returns How many fit.
 */
function fittingCount(widths: number[], gap: number, room: number): number {
  // How wide the run is up to and including each control, a gap before every one but the first
  const runWidths = widths.reduce<number[]>(
    (runs, width, index) => [...runs, (index === 0 ? 0 : runs[index - 1] + gap) + width],
    []
  )

  // The runs that fit, which are the first ones, since every run is wider than the one before
  return runWidths.filter((runWidth) => runWidth <= room + SUBPIXEL_TOLERANCE_PX).length
}

/**
 * Decides how many controls keep their place on a row: the pinned ones at its end, and as many of the others as fit
 * beside them, counted from the first, the rest left off it. Once one is left off, a row with a menu keeps room for
 * the menu too. While any control's width is unknown, every control stands on the row so that it can be measured.
 * While only the menu's is, the controls are fitted without the menu, which then stands and is measured.
 *
 * @param measures - What the row has measured, or null before it measured anything.
 * @param controls - How many controls there are, how many of them are pinned, and whether a menu joins them.
 * @returns How many of the controls that can leave the row keep their place on it, counted from the first.
 */
export function fitRow(
  measures: RowMeasures | null,
  { itemCount, pinnedCount, hasMenu }: RowControls
): number {
  // How many controls can leave the row
  const unpinnedCount = itemCount - pinnedCount

  // Every control's width, where each one is known
  const widths = Array.from({ length: itemCount }, (_unused, index) => measures?.widths[index])

  // Some width still unknown, so every control on the row, for the measuring
  if (measures === null || widths.some((width) => width === undefined)) return unpinnedCount

  // The widths, every one now known
  const knownWidths = widths as number[]

  // The pinned controls' run, and the gap setting it apart from the controls before it
  const pinnedRun = knownWidths
    .slice(unpinnedCount)
    .reduce((sum, width) => sum + width + measures.gap, 0)

  // The widths of the controls that can leave
  const unpinnedWidths = knownWidths.slice(0, unpinnedCount)

  // The room they have beside the pinned ones
  const unpinnedRoom = measures.room - pinnedRun

  // As many of them as fit there, which is every one where they all do
  const fitCount = fittingCount(unpinnedWidths, measures.gap, unpinnedRoom)

  // The menu's width, unknown until it stood on the row
  const menuWidth = measures.widths[itemCount]

  // The count as it stands where every control fits, so no menu shows, where the row has no menu, or where the menu
  // is still to be measured
  if (fitCount === unpinnedCount || !hasMenu || menuWidth === undefined) return fitCount

  // As many as fit beside the menu, and the gap setting it apart from them
  return fittingCount(unpinnedWidths, measures.gap, unpinnedRoom - menuWidth - measures.gap)
}
