import type { Locator } from '@playwright/test'

/**
 * Where an element's left and right edges sit on the page.
 *
 * @param element - The element.
 *
 * @returns The element's left edge, then its right edge.
 */
export async function horizontalEdgesOf(element: Locator): Promise<[number, number]> {
  // The element's box
  const box = await element.boundingBox()

  // An element that isn't on screen has no edges
  if (box === null) throw new Error('The element is not on screen')

  // The element's left and right edges
  return [box.x, box.x + box.width]
}
