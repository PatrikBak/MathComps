import { useTranslations } from 'next-intl'
import { useCallback } from 'react'

import { describeUser } from '@/components/features/profile/model/user-identity'

import type { GradeClaim } from '../../grades/model/grade-cell'

/**
 * Words naming who holds a grade: the reader, or another grader by name.
 *
 * @returns A function which says who holds a grade.
 */
export function useClaimLabel(): (claim: GradeClaim) => string {
  // Claim copy
  const t = useTranslations('admin.grading.claim')

  // Profile copy
  const tProfile = useTranslations('profile')

  // A function which says who holds a grade
  return useCallback(
    (claim: GradeClaim) =>
      // The reader, or the other grader by name
      claim.isOwn
        ? t('heldByYou')
        : t('heldBy', { name: describeUser(claim.holder, tProfile('defaultUser')) }),
    [t, tProfile]
  )
}
