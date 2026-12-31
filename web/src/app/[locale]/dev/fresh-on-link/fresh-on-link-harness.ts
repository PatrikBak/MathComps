/** The page's route, without its locale. */
export const HARNESS_ROUTE = '/dev/fresh-on-link'

/** The page's own words, which read the same in every locale. */
export const HARNESS_COPY = {
  /** The name of the button counting its own presses. */
  press: 'Press',
  /**
   * What the page says about the presses so far.
   *
   * @param count - How many there have been.
   *
   * @returns The sentence.
   */
  presses: (count: number) => `Pressed ${count} times`,
}
