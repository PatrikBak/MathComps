/**
 * How wide a control is, in pixels, on either side of the `sm` breakpoint.
 */
type ControlWidth = {
  /** The control's width while the viewport is narrower than `sm`. */
  small: number
  /** The control's width from `sm` on. */
  large: number
}

/**
 * A control of a fixed width, which snaps to another width at the `sm` breakpoint.
 */
export type HarnessControl = {
  /** The control's name, which is also all it shows. */
  name: string
  /** The control's width on either side of the `sm` breakpoint. */
  width: ControlWidth
}

/**
 * A row of controls, fitted to whatever width the page gives it.
 */
export type HarnessRow = {
  /** The row's name, which titles its section. */
  title: string
  /** The row's controls, in the order they stand on it. */
  controls: readonly HarnessControl[]
  /** How many controls at the end stay on the row however narrow it gets. */
  pinnedCount: number
  /** The menu standing last on the row while any control is left off it, null for a row without one. */
  menu: HarnessControl | null
}

/** The page's route, without its locale. */
export const HARNESS_ROUTE = '/dev/fitted-row'

/** The space each row keeps between neighbouring controls, in pixels. */
export const ROW_GAP_PX = 8

/** The padding inside each row, on every side, in pixels. */
export const ROW_PADDING_PX = 4

/** The page's own words, which read the same in every locale. */
export const HARNESS_COPY = {
  /** The label of the input setting a row's width. */
  width: 'Row width in pixels',
  /** The name each row of controls goes by. */
  row: 'Controls',
}

/**
 * The controls of every row, in their order. Their widths rise and fall along the row, so a later control can fit
 * in room an earlier one has no place in.
 */
const CONTROLS: readonly HarnessControl[] = [
  { name: 'A', width: { small: 40, large: 60 } },
  { name: 'B', width: { small: 48, large: 72 } },
  { name: 'C', width: { small: 32, large: 48 } },
  { name: 'D', width: { small: 24, large: 36 } },
  { name: 'E', width: { small: 36, large: 54 } },
]

/** The menu a row offers its left-off controls in. */
export const ROW_MENU: HarnessControl = { name: 'More', width: { small: 28, large: 42 } }

/** A row whose last control stays on it however narrow it gets, and which has no menu. */
export const PINNED_ROW: HarnessRow = {
  title: 'Last control pinned',
  controls: CONTROLS,
  pinnedCount: 1,
  menu: null,
}

/** A row whose every control can leave it, for the menu standing last on it. */
export const MENU_ROW: HarnessRow = {
  title: 'Menu last',
  controls: CONTROLS,
  pinnedCount: 0,
  menu: ROW_MENU,
}

/** The rows on the page. */
export const HARNESS_ROWS: readonly HarnessRow[] = [PINNED_ROW, MENU_ROW]
