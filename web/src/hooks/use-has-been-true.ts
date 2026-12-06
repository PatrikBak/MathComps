import { useState } from 'react'

/**
 * Whether a flag has been true on any render so far. Once it has, the answer stays true.
 *
 * @param value - The flag as it stands on this render.
 *
 * @returns True from the first render the flag is true on.
 */
export function useHasBeenTrue(value: boolean): boolean {
  // Whether the flag has been true, starting from its first value
  const [hasBeenTrue, setHasBeenTrue] = useState(value)

  // The flag's first true is remembered from this render on
  if (value && !hasBeenTrue) setHasBeenTrue(true)

  // The remembered answer
  return hasBeenTrue
}
