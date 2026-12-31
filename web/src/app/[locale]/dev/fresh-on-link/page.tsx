'use client'

import { useCounter } from '@mantine/hooks'
import { Suspense } from 'react'

import { Button } from '@/components/shared/components/Button'
import { FreshOnLink } from '@/components/shared/components/FreshOnLink'

import { HARNESS_COPY } from './fresh-on-link-harness'

/**
 * A button and how many times it has been pressed, starting from none.
 */
function PressCounter() {
  // How many presses there have been
  const [count, { increment }] = useCounter(0)

  // The button, then the count
  return (
    <div className="space-y-2">
      <Button variant="secondary" onClick={increment}>
        {HARNESS_COPY.press}
      </Button>
      <p role="status">{HARNESS_COPY.presses(count)}</p>
    </div>
  )
}

/**
 * Dev-only harness for {@link FreshOnLink} on its own: a counter inside it, whose count shows whether it has started
 * over.
 */
export default function FreshOnLinkPage() {
  // The counter, drawn in the browser, which holds the address the links name things on
  return (
    <Suspense fallback={null}>
      <div className="mx-auto max-w-3xl px-4 py-8">
        <FreshOnLink>
          <PressCounter />
        </FreshOnLink>
      </div>
    </Suspense>
  )
}
