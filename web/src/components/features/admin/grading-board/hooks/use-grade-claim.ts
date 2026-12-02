import { useQueryClient } from '@tanstack/react-query'
import { useTranslations } from 'next-intl'
import { useCallback } from 'react'

import { useSignedInIdentity } from '@/components/features/profile/hooks/use-signed-in-identity'
import type { ApiCaller } from '@/hooks/use-api'
import { useOptimisticMutation } from '@/hooks/use-optimistic-mutation'
import type { ApiResult } from '@/types/api'

import {
  BOARD_WRITE_KEY,
  refreshBoardsOnceSettled,
  writeCachedClaim,
} from '../../grades/hooks/grade-cache'
import type { PairIds } from '../../grades/model/grade-types'
import { claimGrade, releaseGrade } from '../services/grading-service'

/**
 * Whether a grader takes a grade or releases it.
 */
type ClaimAction = 'claim' | 'release'

/**
 * One grader taking one entrant's grade on one problem, or releasing it.
 */
type ClaimWrite = PairIds & {
  /** Which way the hold changes. */
  action: ClaimAction
}

/** The call sending each way a hold changes. */
const SEND: Record<
  ClaimAction,
  (apiCall: ApiCaller, problemId: string, userId: string) => Promise<ApiResult<void>>
> = {
  claim: claimGrade,
  release: releaseGrade,
}

/** Whether each way a hold changes leaves the grader holding the grade. */
const LEAVES_HELD: Record<ClaimAction, boolean> = {
  claim: true,
  release: false,
}

/** The scope every claim write shares, so a quick take and release reach the server in the order they were made. */
const CLAIM_WRITES_SCOPE = { id: 'admin-grading-claim' }

/**
 * What {@link useGradeClaim} hands back.
 */
type UseGradeClaimResult = {
  /** Takes one entrant's grade on one problem for the signed-in grader, showing it before the server has it. */
  claim: (address: PairIds) => void
  /** Releases one entrant's grade on one problem, showing it before the server has it. */
  release: (address: PairIds) => void
}

/**
 * Takes grades and releases them.
 *
 * Each change lands on every cached board at once. The boards are read again once the last write to them settles,
 * so a refused change, as when another grader got there first, shows who really holds the grade.
 *
 * @returns The ways to take and release, as described by {@link UseGradeClaimResult}.
 */
export function useGradeClaim(): UseGradeClaimResult {
  // Claim copy
  const t = useTranslations('admin.grading.claim')

  // The cache the boards live in
  const queryClient = useQueryClient()

  // Who is grading, none while signed out
  const grader = useSignedInIdentity()

  // A function which shows a change to a hold before the server has it
  const showChange = ({ action, ...address }: ClaimWrite) => {
    // No grader to stamp the hold with, though a change only ever runs signed in
    if (grader === null) return

    // Held by the grader once taken, by nobody once released
    writeCachedClaim(
      queryClient,
      address,
      LEAVES_HELD[action] ? { holder: grader, isOwn: true } : null
    )
  }

  // The write itself, which lands in the cache before the server answers
  const { mutate } = useOptimisticMutation<void, ClaimWrite, void>({
    apiFn: (apiCall, { action, problemId, userId: studentId }) =>
      // The call for the way the hold changes
      SEND[action](apiCall, problemId, studentId),
    // Changes reach the server in the order they were made, so the last to land is the one that decides
    scope: CLAIM_WRITES_SCOPE,
    mutationKey: BOARD_WRITE_KEY,
    onMutate: (write) =>
      // The hold as the change leaves it, straight away
      showChange(write),
    onSettled: () =>
      // Who really holds it, as the server says, once nothing else is out
      refreshBoardsOnceSettled(queryClient),
    authReason: t('failed'),
    errorMessage: t('failed'),
  })

  // A function which takes a grade
  const claim = useCallback((address: PairIds) => mutate({ ...address, action: 'claim' }), [mutate])

  // A function which releases a grade
  const release = useCallback(
    (address: PairIds) => mutate({ ...address, action: 'release' }),
    [mutate]
  )

  // The ways to take and release
  return { claim, release }
}
