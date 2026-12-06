'use client'

import type { MutateOptions } from '@tanstack/react-query'
import { useIsMutating, useQueryClient } from '@tanstack/react-query'
import { useTranslations } from 'next-intl'

import { useOptimisticMutation } from '@/hooks/use-optimistic-mutation'

import type { TurnReportCategories } from '../model/defense-types'
import { reportTurn, withdrawTurnReport } from '../services/session-service'
import { patchCachedDefenseSession } from './defense-cache'

/**
 * A report being put on one examiner reply.
 */
type PutTurnReportVariables = {
  /** The session the reply was given in. */
  sessionId: string
  /** The reply. */
  turnId: string
  /** Praise alone, or every way the reply went wrong. */
  categories: TurnReportCategories
  /** The student's own account; empty when they gave none. */
  comment: string
}

/**
 * A report being taken back off one examiner reply.
 */
type WithdrawTurnReportVariables = Pick<PutTurnReportVariables, 'sessionId' | 'turnId'>

/**
 * One of the writes, fired with what it writes and told what to do once it lands or is refused.
 *
 * @template TVariables - What the write is fired with.
 */
type TurnReportWrite<TVariables> = (
  variables: TVariables,
  handlers?: MutateOptions<void, unknown, TVariables, unknown>
) => void

/**
 * The writes that change what a student says about the examiner's replies.
 */
type UseTurnReportWritesResult = {
  /** Puts a report on a reply, replacing whatever it carried. */
  put: TurnReportWrite<PutTurnReportVariables>
  /** Takes a reply's report back off. */
  withdraw: TurnReportWrite<WithdrawTurnReportVariables>
  /** Whether any write about the replies is still on its way, wherever it was fired from. */
  isWriting: boolean
}

/**
 * The key every report write is filed under, so the writes still out can be counted.
 */
const TURN_REPORT_WRITES = ['defense-turn-report']

/**
 * Putting a report on one of the examiner's replies and taking it back off, each keeping the cached
 * conversations in step once it lands. What the open transcript shows meanwhile is the caller's.
 *
 * @returns The writes.
 */
export function useTurnReportWrites(): UseTurnReportWritesResult {
  // Defense-surface copy
  const t = useTranslations('defense')

  // Cache handle for the defense lists
  const queryClient = useQueryClient()

  // Whether a write about the replies is still out
  const isWriting = useIsMutating({ mutationKey: TURN_REPORT_WRITES }) > 0

  // What the student is told when a write can't be made or doesn't land, which is the same whichever write it was
  const failureCopy = {
    authReason: t('feedbackAuthReason'),
    errorMessage: t('feedbackError'),
  }

  // Records the report
  const putMutation = useOptimisticMutation<void, PutTurnReportVariables>({
    apiFn: (apiCall, variables) =>
      reportTurn(
        apiCall,
        variables.sessionId,
        variables.turnId,
        variables.categories,
        variables.comment
      ),
    // The stored session carries its reports, so a reopened conversation has to show the new one
    onSuccess: (_data, variables) =>
      patchCachedDefenseSession(queryClient, variables.sessionId, (session) => ({
        ...session,
        reports: [
          ...session.reports.filter((report) => report.turnId !== variables.turnId),
          {
            turnId: variables.turnId,
            categories: variables.categories,
            comment: variables.comment || null,
          },
        ],
      })),
    // Lands after every report write fired before it, so the last one fired is the one the record keeps
    scope: { id: TURN_REPORT_WRITES.join(':') },
    // Counted with every other report write
    mutationKey: TURN_REPORT_WRITES,
    ...failureCopy,
  })

  // Takes the report back off the reply
  const withdrawMutation = useOptimisticMutation<void, WithdrawTurnReportVariables>({
    apiFn: (apiCall, variables) =>
      withdrawTurnReport(apiCall, variables.sessionId, variables.turnId),
    // The stored session carries its reports, so a reopened conversation has to stop showing this one
    onSuccess: (_data, variables) =>
      patchCachedDefenseSession(queryClient, variables.sessionId, (session) => ({
        ...session,
        reports: session.reports.filter((report) => report.turnId !== variables.turnId),
      })),
    // Lands after every report write fired before it, so the last one fired is the one the record keeps
    scope: { id: TURN_REPORT_WRITES.join(':') },
    // Counted with every other report write
    mutationKey: TURN_REPORT_WRITES,
    ...failureCopy,
  })

  // The writes, fired straight through
  return {
    put: putMutation.mutate,
    withdraw: withdrawMutation.mutate,
    isWriting,
  }
}
