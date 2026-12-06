'use client'

import { useDisclosure } from '@mantine/hooks'

import { ProseLink } from '@/components/shared/components/ProseLink'

import { type ReasonOption } from './contact-reasons'
import { LazyContactModal } from './LazyContactModal'

/**
 * Props for {@link ProseContactLink}.
 */
type ProseContactLinkProps = {
  /** Reason to pre-select. */
  reason: ReasonOption
  /** The link's visible text. */
  children: React.ReactNode
}

/**
 * A sentence-level mention that opens the contact modal, reading as an inline prose link.
 */
export function ProseContactLink({ reason, children }: ProseContactLinkProps) {
  // Modal open-state plus its open/close handlers
  const [isModalOpen, { open: openModal, close: closeModal }] = useDisclosure(false)

  // The link and the modal it opens
  return (
    <>
      <ProseLink onClick={openModal}>{children}</ProseLink>
      <LazyContactModal isOpen={isModalOpen} onClose={closeModal} reason={reason} />
    </>
  )
}
