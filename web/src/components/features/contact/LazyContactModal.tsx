'use client'

import dynamic from 'next/dynamic'
import { useTranslations } from 'next-intl'
import { Suspense } from 'react'

import { Modal } from '@/components/shared/components/Modal'
import { useHasBeenTrue } from '@/hooks/use-has-been-true'

import { type ReasonOption } from './contact-reasons'

/**
 * The contact form, loaded on demand: it brings a schema validator and a form library, and most
 * visits never open it.
 */
const ContactModal = dynamic(() => import('./ContactModal'))

/**
 * Props for {@link ContactModalPlaceholder}.
 */
type ContactModalPlaceholderProps = {
  /** Dismisses the placeholder */
  onClose: () => void
}

/**
 * A placeholder for the form while its chunk downloads, so the click that opened it lands on something.
 *
 * Its caller renders it only while the modal is meant to be open, which is why it can hardcode
 * `isOpen`.
 */
function ContactModalPlaceholder({ onClose }: ContactModalPlaceholderProps) {
  // Contact-surface copy
  const tContact = useTranslations('contact')

  // Copy shared across surfaces
  const tCommon = useTranslations('common')

  return (
    <Modal isOpen onClose={onClose} title={tContact('title')} showCloseButton>
      <p className="py-8 text-center text-sm text-muted">{tCommon('loading')}</p>
    </Modal>
  )
}

/**
 * Props for {@link LazyContactModal}.
 */
type LazyContactModalProps = {
  /** Whether the modal is open. */
  isOpen: boolean
  /** Closes the modal. */
  onClose: () => void
  /** Reason to pre-select when the modal opens */
  reason?: ReasonOption
}

/**
 * The contact form's modal, mounted on its first open and kept mounted after.
 */
export function LazyContactModal({ isOpen, onClose, reason }: LazyContactModalProps) {
  // Whether the form has ever been opened
  const hasOpened = useHasBeenTrue(isOpen)

  // Nothing until the form first opens
  if (!hasOpened) return null

  // The form, or its placeholder while the form's chunk downloads
  return (
    <Suspense fallback={isOpen ? <ContactModalPlaceholder onClose={onClose} /> : null}>
      <ContactModal isOpen={isOpen} onClose={onClose} defaultReason={reason} />
    </Suspense>
  )
}
