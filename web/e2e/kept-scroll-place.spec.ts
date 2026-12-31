import {
  HARNESS_COPY,
  HARNESS_ROUTE,
} from '@/app/[locale]/dev/kept-scroll-place/kept-scroll-place-harness'

import { comeBackByLink, ELSEWHERE_PATH, followLink } from './support/address'
import { twoFramesLater } from './support/interaction'
import { expect, SETTLE_TIMEOUT_MS, test } from './support/test'
import { recordPaintedPlaces } from './support/watchers'

/** The dev page holding a box that keeps its place, in English. */
const HARNESS_PATH = `/en${HARNESS_ROUTE}`

/** How far down the box is left, in pixels. */
const LEFT_AT_PX = 400

test.describe('a box that keeps its place while the reader is off the page', () => {
  test('stands where the reader left it every time they come back', async ({ page }) => {
    // The page
    await page.goto(HARNESS_PATH)

    // The box, on the page as the reader sees it
    const box = page.getByRole('region', { name: HARNESS_COPY.box })

    // Scrolled
    await box.evaluate((element, top) => element.scrollTo({ top }), LEFT_AT_PX)
    await twoFramesLater(page)

    // Every place it is painted at from now on
    const places = await recordPaintedPlaces(box)

    // Off the page, and a step back
    await followLink(page, ELSEWHERE_PATH)
    await page.goBack()
    await expect(box).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })

    // Off it again to the same page, which Next has kept too by now, and a link back
    await comeBackByLink(page, HARNESS_PATH)
    await expect(box).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
    await twoFramesLater(page)

    // Never painted anywhere else
    expect(await places()).toEqual([LEFT_AT_PX])
  })
})
