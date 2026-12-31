import { useQueryClient } from '@tanstack/react-query'
import { useTranslations } from 'next-intl'
import { useCallback } from 'react'

import { useOptimisticMutation } from '@/hooks/use-optimistic-mutation'

import type { SchemeChange } from '../model/grade-proposal-types'
import { markSchemeSeen as sendSchemeSeen } from '../services/grade-service'
import { writeCachedSchemeSeen } from './grade-cache'

/**
 * One change of one problem's marking scheme the grader has opened.
 */
type SeenScheme = {
  /** The problem. */
  problemId: string
  /** The change. */
  change: SchemeChange
}

/**
 * What {@link useMarkSchemeSeen} hands back.
 */
export type UseMarkSchemeSeenResult = {
  /** Counts a change of a problem's marking scheme as seen by the grader. */
  markSchemeSeen: (problemId: string, change: SchemeChange) => void
}

/**
 * Counts changes of marking schemes as seen. Once the server has taken one, no cached suggestion shows it as new.
 *
 * A write that fails says nothing: the change stays new, and the next opening sends it again.
 *
 * @returns The way to count a change as described by {@link UseMarkSchemeSeenResult}.
 */
export function useMarkSchemeSeen(): UseMarkSchemeSeenResult {
  // Grades copy
  const t = useTranslations('admin.grades')

  // The cache the suggestions live in
  const queryClient = useQueryClient()

  // The write, whose success reaches the cache
  const { mutate } = useOptimisticMutation<void, SeenScheme>({
    apiFn: (apiCall, { problemId, change }) => sendSchemeSeen(apiCall, problemId, change),
    onSuccess: (_nothing, { problemId, change }) =>
      // The change, no longer new on any cached suggestion
      writeCachedSchemeSeen(queryClient, problemId, change),
    authReason: t('authReason'),
    errorMessage: null,
  })

  // Counts one change as seen
  const markSchemeSeen = useCallback(
    (problemId: string, change: SchemeChange) => mutate({ problemId, change }),
    [mutate]
  )

  // The way to count a change as seen
  return { markSchemeSeen }
}
