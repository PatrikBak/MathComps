import { useLocalStorage } from '@mantine/hooks'

import { SEEN_SCHEME_CHANGES_STORAGE_KEY } from '@/constants/local-storage-constants'

/**
 * What {@link useSeenSchemeChange} returns.
 */
export type UseSeenSchemeChangeResult = {
  /** Whether there is a change the grader has not opened yet. */
  isUnseen: boolean
  /** Counts the change as seen. */
  markSeen: () => void
}

/**
 * Whether the grader has opened a change of a marking scheme, as their browser remembers it.
 *
 * @param changeId - What tells the change from another; null while nothing changed.
 *
 * @returns Whether it is still unseen, and how to mark it seen.
 */
export function useSeenSchemeChange(changeId: string | null): UseSeenSchemeChangeResult {
  // The changes the grader has opened
  const [seenChanges, setSeenChanges] = useLocalStorage<string[]>({
    key: SEEN_SCHEME_CHANGES_STORAGE_KEY,
    defaultValue: [],
    // Read before the first paint, so a change already seen never stands out for a moment
    getInitialValueInEffect: false,
  })

  // Whether there is a change not opened yet
  const isUnseen = changeId !== null && !seenChanges.includes(changeId)

  // A function which remembers the change
  const markSeen = () => {
    // Only a change seen for the first time
    if (isUnseen) setSeenChanges((seen) => [...seen, changeId])
  }

  // The flag and the way to clear it
  return { isUnseen, markSeen }
}
