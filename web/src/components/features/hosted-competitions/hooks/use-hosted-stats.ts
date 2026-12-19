'use client'

import { useApiQuery } from '@/hooks/use-api-query'
import { cachePolicy } from '@/lib/query-config'

import type { HostedStats } from '../model/hosted-competition-types'
import { fetchHostedStats } from '../services/hosted-competition-service'
import { hostedStatsQueryKey } from './hosted-competition-cache'

/**
 * The {@link HostedStats} of the finished groups.
 *
 * Undefined until the stats arrive, and for as long as the read fails, as it does against a server that has no
 * such route.
 *
 * @returns The stats, once they have arrived.
 */
export function useHostedStats(): HostedStats | undefined {
  // The stats of the finished groups
  const { data } = useApiQuery({
    queryKey: hostedStatsQueryKey(),
    fetch: fetchHostedStats,
    requireAuth: false,
    // What the finished groups left behind moves as a group closes and as graders mark
    cachePolicy: cachePolicy.live,
  })

  // Whatever has arrived
  return data
}
