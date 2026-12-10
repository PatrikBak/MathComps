import { on, over, PAGE, type Pair } from './surfaces'

// What a toast of each type is filled with, which is solid and so hides the page under it
const SUCCESS_TOAST = over(PAGE, 'bg-toast-success')
const ERROR_TOAST = over(PAGE, 'bg-toast-error')
const INFO_TOAST = over(PAGE, 'bg-toast-info')
const WARNING_TOAST = over(PAGE, 'bg-toast-warning')

/** What a toast with no colour of its own is filled with. */
const NEUTRAL_TOAST = over(PAGE, 'bg-surface-raised')

/** Every colour drawn on a toast: its text, and an action's label at rest and under the pointer. */
export const TOAST_PAIRS: readonly Pair[] = [
  ...on(SUCCESS_TOAST, 'text', {
    'text-white': 'HandoutActions, use-avatar-picker',
  }),
  ...on(ERROR_TOAST, 'text', {
    'text-white': 'ContactModal, use-problem-search',
  }),
  ...on(INFO_TOAST, 'text', {
    'text-white': 'use-toggle-list-item, use-toggle-problem-action',
  }),
  ...on(WARNING_TOAST, 'text', {
    'text-white': 'use-login-prompt-toast, use-entry-guard',
  }),
  ...on(NEUTRAL_TOAST, 'text', {
    'text-foreground': 'use-editor-uploads, use-problem-search',
  }),
  ...on(over(ERROR_TOAST, 'bg-wash-strong'), 'text', {
    'text-white': 'use-problem-search, use-solution-read-notices',
  }),
  ...on(over(INFO_TOAST, 'bg-wash-strong'), 'text', {
    'text-white': 'use-toggle-list-item, use-toggle-problem-action',
  }),
  ...on(over(WARNING_TOAST, 'bg-wash-strong'), 'text', {
    'text-white': 'use-login-prompt-toast, use-entry-guard',
  }),
]
