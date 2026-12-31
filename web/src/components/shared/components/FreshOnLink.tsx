'use client'

import type { ReactNode } from 'react'
import { Fragment, useState } from 'react'

import { useLinkArrival } from '@/hooks/use-link-arrival'

/**
 * Props for the {@link FreshOnLink} component.
 */
type FreshOnLinkProps = {
  /** What starts over. */
  children: ReactNode
}

/**
 * Starts its children over when a link from another page brings the reader back with something named in its query, so
 * the link shows what it would on a first visit, with nothing left open from the last one. A bare link brings the
 * children back as the reader left them, and so does every other way back. {@link useLinkArrival} says which ways back
 * count as a link.
 */
export function FreshOnLink({ children }: FreshOnLinkProps) {
  // How many times the children have started over
  const [restarts, setRestarts] = useState(0)

  // Another start with every link naming something
  useLinkArrival((searchParams) => {
    // A bare link names nothing to start over for
    if (searchParams.toString() !== '') setRestarts(restarts + 1)
  })

  return <Fragment key={restarts}>{children}</Fragment>
}
