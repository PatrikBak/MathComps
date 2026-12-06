import type { Locator } from '@playwright/test'

/**
 * The value each slider in a scope reads as, as assistive tech reads it.
 *
 * @param scope - Where the sliders sit.
 *
 * @returns Each slider's value text, in the order the sliders run; null where one has none.
 */
export function sliderTexts(scope: Locator): Promise<(string | null)[]> {
  // Each slider's value, as its text reads
  return scope
    .getByRole('slider')
    .evaluateAll((sliders) => sliders.map((slider) => slider.getAttribute('aria-valuetext')))
}
