'use client'

import { useMemo } from 'react'

import {
  type AddressedChoice,
  addressedOptionOf,
  addressedOptionQuery,
  type AddressedValue,
} from '@/components/shared/utils/url-utils'
import { useAddressedState } from '@/hooks/use-addressed-state'

/**
 * What {@link useAddressedChoice} hands back.
 *
 * @template TOption - One of the options.
 */
export type UseAddressedChoiceResult<TOption extends string> = {
  /** The option picked. */
  option: TOption
  /** Picks another option. */
  choose: (option: TOption) => void
}

/**
 * A setting carried in the URL, so a reload or a link opens on it too. It starts at what the URL says as the hook
 * first runs. A step back or forward through history takes it to the option that step's URL says. Changing it leaves
 * every other query parameter as it stands.
 *
 * @template TOption - One of the options.
 *
 * @param choice - The setting, the same object on every render.
 *
 * @returns The option picked and the way to pick another.
 */
export function useAddressedChoice<TOption extends string>(
  choice: AddressedChoice<TOption>
): UseAddressedChoiceResult<TOption> {
  // The setting's place on the URL, in the one query parameter it owns
  const address = useMemo(
    (): AddressedValue<TOption> => ({
      params: [choice.param],
      read: (searchParams) => addressedOptionOf(searchParams, choice),
      toQuery: (option) => addressedOptionQuery(choice, option),
    }),
    [choice]
  )

  // The option picked, the URL's at first
  const [option, setOption] = useAddressedState({ address })

  // The option picked and the way to pick another, the same object while the option stays
  return useMemo(() => ({ option, choose: setOption }), [option, setOption])
}
