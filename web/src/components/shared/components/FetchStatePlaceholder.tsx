'use client'

import { WifiOff } from 'lucide-react'
import { useTranslations } from 'next-intl'
import type { ComponentType, ReactNode } from 'react'

import { LoadingSpinner } from '@/components/shared/components/LoadingSpinner'
import { assertNever } from '@/components/shared/utils/assert-never'
import type { QueryUiState } from '@/lib/query-ui-state'

/**
 * Props a frame of the waiting and connection states takes.
 */
type FetchStateFrameProps = {
  /** The state standing in the frame. */
  children: ReactNode
}

/**
 * Props every {@link FetchStatePlaceholder} takes, whatever frames its waiting and connection states.
 */
type FetchStatePlaceholderBaseProps = {
  /** What the fetch is doing. */
  uiState: QueryUiState
  /** What stands in place of the results once the fetch arrived and held nothing. */
  empty: ReactNode
  /** What stands in place of the results once the fetch gave up. */
  failed: ReactNode
}

/**
 * Props of a {@link FetchStatePlaceholder} whose waiting and connection states stand in a plain `div`.
 */
type DivFramedPlaceholderProps = FetchStatePlaceholderBaseProps & {
  /** Classes for the `div` the waiting and connection states stand in. */
  className: string
}

/**
 * Props of a {@link FetchStatePlaceholder} whose waiting and connection states stand in a frame component.
 */
type ComponentFramedPlaceholderProps = FetchStatePlaceholderBaseProps & {
  /** The component the waiting and connection states stand in. */
  as: ComponentType<FetchStateFrameProps>
}

/**
 * What a surface shows in place of what it was reading, the waiting and connection states in a plain `div`.
 *
 * Waiting and losing the connection read the same wherever they happen, so they are worded here once.
 * What an empty result and a failure mean is the surface's own business.
 */
export function FetchStatePlaceholder(props: DivFramedPlaceholderProps): ReactNode
/**
 * What a surface shows in place of what it was reading, the waiting and connection states in a frame
 * component.
 */
export function FetchStatePlaceholder(props: ComponentFramedPlaceholderProps): ReactNode
export function FetchStatePlaceholder(
  props: DivFramedPlaceholderProps | ComponentFramedPlaceholderProps
) {
  // Connection copy
  const t = useTranslations('ui.network')

  // A function which puts a waiting or connection state in the caller's frame
  const frame = (state: ReactNode) =>
    'as' in props ? <props.as>{state}</props.as> : <div className={props.className}>{state}</div>

  // What stands in place of the results depends on how far the fetch got
  switch (props.uiState.kind) {
    // Nothing has arrived yet
    case 'loading':
      return frame(<LoadingSpinner />)

    // Still trying, so a spinner is the honest thing to show
    case 'retrying':
      return frame(
        <>
          <LoadingSpinner />
          <p className="text-sm text-muted">{t('retrying')}</p>
        </>
      )

    // The connection went before it did. No retry: the fetch resumes by itself once it is back.
    case 'offline':
      return frame(
        <>
          <WifiOff size={22} className="text-muted" aria-hidden="true" />
          <p className="font-medium text-foreground">{t('offlineTitle')}</p>
          <p className="text-sm text-muted">{t('offlineHint')}</p>
        </>
      )

    // It gave up, which the surface says in its own words
    case 'failed':
      return props.failed

    // It arrived and held nothing, which is not the same as never arriving
    case 'ready':
      return props.empty

    // A state outside the union, which the type system rules out
    default:
      return assertNever(props.uiState)
  }
}
