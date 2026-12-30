/**
 * Key used to store the slug of a problem that the user attempted to like while unauthenticated.
 * Used to restore the action after login.
 */
export const PENDING_PROBLEM_LIKE_STORAGE_KEY = 'pending-problem-like'

/**
 * Key used to store the slug of a problem that the user attempted to mark while unauthenticated.
 * Used to restore the action after login.
 */
export const PENDING_PROBLEM_MARK_STORAGE_KEY = 'pending-problem-mark'

/**
 * Key used to store the comment and the reaction the user pressed on it while unauthenticated.
 * Used to restore the action after login.
 */
export const PENDING_COMMENT_REACTION_STORAGE_KEY = 'pending-comment-reaction'

/**
 * Key used to store the user's preference for showing technique tags in the problems library.
 * Currently uses localStorage, i.e. it is not user-specific for now.
 */
export const SHOW_TECHNIQUE_TAGS_STORAGE_KEY = 'showTechniqueTags'

/**
 * Key used to store the user's preference for keeping the screen awake while reading handouts.
 * Currently uses localStorage, i.e. it is not user-specific for now.
 */
export const KEEP_SCREEN_ON_STORAGE_KEY = 'keepScreenOn'

/**
 * Key used to store the return URL during the authentication flow (persists through redirects).
 * Note: This is used with sessionStorage.
 */
export const AUTH_RETURN_URL_STORAGE_KEY = 'auth_return_url'

/**
 * Key used to store the comment target (news/problem) that the user was viewing
 * when they were prompted to log in. Used to re-open the comment modal.
 */
export const PENDING_COMMENT_TARGET_STORAGE_KEY = 'pending-comment-target'

/**
 * Key a draft kept nowhere stands on, holding nothing any draft reads back.
 */
export const UNKEPT_DRAFT_STORAGE_KEY = 'persistent-draft:unused'

/**
 * Prefix under which a reader's unsent composer text about a problem is kept, so a half-written solution
 * survives closing the chat or reloading the page.
 */
export const DEFENSE_DRAFT_STORAGE_PREFIX = 'defense-draft'

/**
 * Prefix under which a reader's unsent composer photos about a problem are kept: those whose text is in the message
 * and the read ones waiting beside it. They survive closing the chat or reloading the page.
 */
export const DEFENSE_DRAFT_PHOTOS_STORAGE_PREFIX = 'defense-draft-photos'

/**
 * Prefix under which a comment written but not yet sent is kept, so leaving the thread or reloading the page never
 * costs it.
 */
export const COMMENT_DRAFT_STORAGE_PREFIX = 'comment-draft'

/**
 * Key used to store which deployment's page last reloaded itself over a chunk that failed to load, and when.
 * Note: This is used with sessionStorage.
 */
export const CHUNK_LOAD_RELOAD_STORAGE_KEY = 'chunk-load-reload'

/**
 * localStorage key holding the changes of marking schemes a grader has already opened.
 */
export const SEEN_SCHEME_CHANGES_STORAGE_KEY = 'seen-scheme-changes'
