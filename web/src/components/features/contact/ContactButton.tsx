'use client'

import { useDisclosure } from '@mantine/hooks'

import { LinkOrButton } from '@/components/shared/components/LinkOrButton'

import { type ReasonOption } from './contact-reasons'
import { LazyContactModal } from './LazyContactModal'

/**
 * Props for {@link ContactButton}.
 */
type ContactButtonProps = {
  /** Reason to pre-select when the modal opens */
  reason?: ReasonOption
  /** The button's visible content */
  children: React.ReactNode
  /** Class names for the trigger button */
  className: string
}

/**
 * A trigger that opens the contact modal, optionally pre-selecting a reason.
 */
export default function ContactButton({ reason, children, className }: ContactButtonProps) {
  // Modal open-state plus its open/close handlers
  const [isModalOpen, { open: openModal, close: closeModal }] = useDisclosure(false)

  // Render the trigger and the modal it controls
  return (
    <>
      <LinkOrButton onClick={openModal} className={className}>
        {children}
      </LinkOrButton>

      <LazyContactModal isOpen={isModalOpen} onClose={closeModal} reason={reason} />
    </>
  )
}
