'use client'

import { MessageSquare } from 'lucide-react'

import { CountBadge } from '@/components/shared/components/CountBadge'
import { Modal } from '@/components/shared/components/Modal'
import { isAwaitingAnswer } from '@/lib/query-ui-state'

import { useFetchComments } from '../hooks/use-fetch-comments'
import type { CommentTarget } from '../services/comment-api-types'
import { countAllComments } from '../utils/comment-utils'
import { CommentSection } from './CommentSection'

/**
 * Props for the {@link CommentModal} component.
 */
type CommentModalProps = {
  /** Whether the modal is open. */
  isOpen: boolean
  /** Called when the modal should close. */
  onClose: () => void
  /** Title displayed in the modal header (e.g., article title). */
  title: string
  /** The target entity being commented on. */
  target: CommentTarget
}

/**
 * Props for the {@link ThreadCountBadge} component.
 */
type ThreadCountBadgeProps = {
  /** The thread counted. */
  target: CommentTarget
}

/**
 * A badge counting the comments in a thread, off the thread itself so the badge and the thread under it agree.
 */
function ThreadCountBadge({ target }: ThreadCountBadgeProps) {
  // The target's thread
  const { comments, uiState } = useFetchComments(target)

  // How many comments still stand in the thread, replies included
  const commentCount = countAllComments(comments)

  // Whether the count on the badge may still change
  const isCountLoading = isAwaitingAnswer(uiState)

  return (
    <CountBadge
      count={commentCount}
      color="indigo"
      isHighlighted={commentCount > 0}
      isLoading={isCountLoading}
      className="mr-5"
    >
      <MessageSquare size={22} />
    </CountBadge>
  )
}

/**
 * A modal for displaying comments on content.
 *
 * Wraps {@link CommentSection} in a modal with a title header to provide context about what is being commented
 * on. The thread is read only while the modal is open, since a page may hold one for every item it lists.
 */
export function CommentModal({ isOpen, onClose, title, target }: CommentModalProps) {
  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      className="max-w-4xl"
      showCloseButton
      align="top"
      title={
        <>
          {/* Title icon */}
          <ThreadCountBadge target={target} />
          {/* Title text */}
          <span>{title}</span>
        </>
      }
    >
      {/* The thread, opened to be written in */}
      <CommentSection target={target} takesCursor />
    </Modal>
  )
}
