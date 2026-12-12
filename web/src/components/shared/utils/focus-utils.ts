/**
 * Where the latest press on the page landed while it was a pointer's; null once a key has been pressed since, and
 * before anything has been pressed at all.
 */
let pointerPressTarget: EventTarget | null = null

/**
 * Notes a press on the page.
 *
 * @param target - Where a pointer's press landed; null for a key's.
 */
export function notePress(target: EventTarget | null): void {
  // Kept as the latest press
  pointerPressTarget = target
}

/**
 * Where the latest press on the page landed, while that press was a pointer's. Read it outside render, since a press
 * changes it without causing one.
 *
 * @returns The element pressed, or null once a key was pressed after it or before anything was pressed at all.
 */
export function latestPointerPressTarget(): EventTarget | null {
  // The press as last noted
  return pointerPressTarget
}

/**
 * Puts focus on an element on the reader's behalf, ringed only when their latest press was a key: after a click it
 * comes without a ring, after Escape or a shortcut with one. A browser left to decide reads a focus moved from code
 * its own way, Safari ringing one even after a click. Passed as a ref, it focuses its element as the element
 * appears, as `autoFocus` does.
 *
 * @param target - The element; null for none, which leaves focus where it is.
 * @param options - How the focus lands, the ring aside.
 */
export function focusForReader(
  target: HTMLElement | null,
  options?: Omit<FocusOptions, 'focusVisible'>
): void {
  // Focused, ringed as the latest press decides
  target?.focus({ ...options, focusVisible: pointerPressTarget === null })
}

/**
 * Puts the cursor in a text field as it appears, as `autoFocus` does. Passed as a ref. A text field marks its focus
 * however it got it, so there is no ring to decide.
 *
 * @param target - The field; null for none, which leaves focus where it is.
 */
export function focusTextField(target: HTMLInputElement | HTMLTextAreaElement | null): void {
  // Focused, as the browser focuses a field by itself
  target?.focus()
}

/**
 * Puts focus on an element on the reader's behalf as it appears, whenever focus rests on the page's body: after the
 * control holding it went away, and also on a page where the reader has focused nothing. Passed as a ref, it suits an
 * element only a press brings onto the page, since one appearing by itself takes the focus from an idle reader.
 *
 * @param target - The element; null for none, which leaves focus where it is.
 */
export function focusIfDropped(target: HTMLElement | null): void {
  // No element, or focus still held by a control, which keeps it
  if (target === null || document.activeElement !== document.body) return

  // Focused, ringed as the latest press decides
  focusForReader(target)
}
