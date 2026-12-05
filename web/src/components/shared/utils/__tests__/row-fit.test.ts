import { describe, expect, it } from 'vitest'

import {
  type DrawnRowControls,
  fitRow,
  placeRowWidths,
  type RowControls,
  type RowMeasures,
} from '../row-fit'

/** Three controls, 100, 80 and 60 wide, 10 apart. */
const MEASURED: Omit<RowMeasures, 'room'> = {
  gap: 10,
  widths: [100, 80, 60],
}

/** The controls of {@link MEASURED}, each free to leave the row. */
const UNPINNED: RowControls = { itemCount: 3, pinnedCount: 0, hasMenu: false }

/** The controls of {@link MEASURED}, the last staying on the row however narrow it gets. */
const LAST_PINNED: RowControls = { itemCount: 3, pinnedCount: 1, hasMenu: false }

/** The controls of {@link MEASURED}, each free to leave the row for a menu standing last on it. */
const WITH_MENU: RowControls = { itemCount: 3, pinnedCount: 0, hasMenu: true }

/** The controls of {@link MEASURED} and a menu 30 wide after them. */
const MEASURED_WITH_MENU: Omit<RowMeasures, 'room'> = {
  gap: 10,
  widths: [100, 80, 60, 30],
}

describe('fitRow', () => {
  it('keeps every control while the run passes the room by a fraction of a pixel, gaps between controls only', () => {
    // A fifth of a pixel short of the whole run of three widths and two gaps, as a zoomed browser measures a row
    // laid out exactly as wide as its controls
    const visibleCount = fitRow({ ...MEASURED, room: 259.8 }, UNPINNED)

    // Every control
    expect(visibleCount).toBe(3)
  })

  it('drops controls from the last, one at a time, a pixel short of each run', () => {
    // A pixel short of the whole run
    const shortOfThree = fitRow({ ...MEASURED, room: 259 }, UNPINNED)

    // Room for the first two
    expect(shortOfThree).toBe(2)

    // A pixel short of the first two
    const shortOfTwo = fitRow({ ...MEASURED, room: 189 }, UNPINNED)

    // Room for the first alone
    expect(shortOfTwo).toBe(1)
  })

  it('keeps a pinned control on the row and drops the others from the last before it', () => {
    // A pixel short of the whole run, the pinned control last in it
    const visibleCount = fitRow({ ...MEASURED, room: 259 }, LAST_PINNED)

    // The second of the two that can leave goes, the first keeping its place before the pinned one
    expect(visibleCount).toBe(1)
  })

  it('stands every control on the row while any width is unknown, so that it can be measured', () => {
    // Nothing measured yet
    const unmeasured = fitRow(null, UNPINNED)

    // Every control
    expect(unmeasured).toBe(3)

    // A control not measured yet, in a row too narrow for the ones that were
    const partlyMeasured = fitRow(
      { ...MEASURED, widths: [100, undefined, 60], room: 120 },
      UNPINNED
    )

    // Every control
    expect(partlyMeasured).toBe(3)
  })

  it('keeps every control and no room for the menu once the whole run fits again', () => {
    // The menu measured, as it was while controls stood off the row, and room for exactly the whole run
    const visibleCount = fitRow({ ...MEASURED_WITH_MENU, room: 260 }, WITH_MENU)

    // Every control, so the menu goes
    expect(visibleCount).toBe(3)
  })

  it('keeps room for the menu once a control is left off', () => {
    // Room for the first two controls, though not beside the menu and the gap before it as well
    const visibleCount = fitRow({ ...MEASURED_WITH_MENU, room: 225 }, WITH_MENU)

    // The first alone, then the gap and the menu
    expect(visibleCount).toBe(1)
  })

  it('fits the controls without the menu while its width is unknown, so that it stands and is measured', () => {
    // The menu never on the row yet, and room for the first two controls without it, though not beside a gap
    const visibleCount = fitRow(
      { ...MEASURED_WITH_MENU, widths: [100, 80, 60, undefined], room: 195 },
      WITH_MENU
    )

    // The first two, which leaves one off, so the menu stands
    expect(visibleCount).toBe(2)
  })
})

/** Five controls, the last pinned, with the first two of the others on screen before it. */
const TWO_OF_FOUR_DRAWN: DrawnRowControls = {
  itemCount: 5,
  pinnedCount: 1,
  hasMenu: false,
  visibleCount: 2,
}

/** Three controls and a menu, the first control on screen and the menu after it. */
const ONE_OF_THREE_DRAWN: DrawnRowControls = {
  itemCount: 3,
  pinnedCount: 0,
  hasMenu: true,
  visibleCount: 1,
}

describe('placeRowWidths', () => {
  it('places the pinned control past the ones off screen, which keep their last widths', () => {
    // The two controls on screen as they last measured, and the pinned one measured for the first time
    const widths = placeRowWidths([100, 80, 50], TWO_OF_FOUR_DRAWN, [100, 80, 70, 60, undefined])

    // The pinned control's width in its place, the two off screen as they were
    expect(widths).toEqual([100, 80, 70, 60, 50])
  })

  it('places the menu past every control', () => {
    // The first control and the menu on screen, the menu measured for the first time
    const widths = placeRowWidths([100, 30], ONE_OF_THREE_DRAWN, [100, 80, 60, undefined])

    // The menu's width after the controls'
    expect(widths).toEqual([100, 80, 60, 30])
  })

  it('forgets the widths off screen once a control on screen measures otherwise', () => {
    // The first control narrower than it last was, as at a breakpoint
    const widths = placeRowWidths([90, 30], ONE_OF_THREE_DRAWN, [100, 80, 60, 30])

    // The ones on screen as measured now, the two off screen unknown until they stand on the row again
    expect(widths).toEqual([90, undefined, undefined, 30])
  })

  it('leaves a control unknown that has never stood on the row', () => {
    // The row's first measuring, with only some controls on screen
    const widths = placeRowWidths([100, 80, 50], TWO_OF_FOUR_DRAWN, null)

    // The controls off screen have no width yet
    expect(widths).toEqual([100, 80, undefined, undefined, 50])
  })
})
