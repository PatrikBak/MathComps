import { DIALOG_PAIRS } from './pairs-dialogs'
import { MENU_PAIRS } from './pairs-menus'
import { PAGE_PAIRS } from './pairs-page'
import { PANEL_PAIRS } from './pairs-panels'
import { TOAST_PAIRS } from './pairs-toasts'
import type { Pair } from './surfaces'

/** Every pairing the site draws. */
export const PAIRS: readonly Pair[] = [
  ...PAGE_PAIRS,
  ...PANEL_PAIRS,
  ...DIALOG_PAIRS,
  ...MENU_PAIRS,
  ...TOAST_PAIRS,
]
