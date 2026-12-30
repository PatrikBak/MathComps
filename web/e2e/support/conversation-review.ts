import type { Locator } from '@playwright/test'

import type {
  ConversationDetail,
  DefenseTurnAttempt,
} from '@/components/features/conversation-review/model/conversation-detail'
import type {
  DefenseTurnPhoto,
  NamedDefenseTarget,
  StoredTurn,
} from '@/components/features/defense/model/defense-types'
import type { UserIdentity } from '@/components/features/profile/model/user-identity'

import messages from '../../messages/en.json'
import { fileLinkTo } from './backend-routes'
import { photosText } from './competitions'
import { expectViewerShut, shownPhoto } from './photo-viewer'
import { expect } from './test'

/**
 * The parts of a conversation chosen by the caller building it.
 */
type ConversationOpening = {
  /** Stable identifier. */
  id: string
  /** Who held it. */
  user: UserIdentity
  /** The problem it was held against. */
  target: NamedDefenseTarget
  /** The problem statement. */
  statement: string
  /** The reference solution. */
  reference: string
  /** The student's first answer. */
  answer: string
  /** When it was started, as an ISO-8601 string. */
  startedAt: string
}

/** How long each draft behind Mathilda's reply took, in the order they were made. */
const DRAFT_DURATIONS_MS = [4000, 5200]

/** How long the student took over their follow-up, from the reply landing to it arriving. */
const FOLLOW_UP_MS = 108_300

/** The draft the leak check sent back. */
const LEAKY_DRAFT = 'Halving both sides gives x = 2 at once.'

/** The reply that went out. */
const REPLY = 'Why does halving keep every solution?'

/** How many turns a partly read conversation holds, enough that neither the read half nor the rest fits on screen. */
const PARTLY_READ_TURNS = 40

/** How far apart the turns of a partly read conversation were said, in milliseconds. */
const PARTLY_READ_SPACING_MS = 60_000

/** What each turn of a partly read conversation says after its number, long enough to fill a few lines. */
const PARTLY_READ_FILLER =
  'Every step of the argument is written out here in full, ' +
  'so that the turn takes up a few lines of the conversation.'

/** What the first turn past a partly read conversation's read stamp opens with. */
export const FIRST_UNREAD_TURN_TEXT = `Turn ${PARTLY_READ_TURNS / 2 + 1}.`

/** What the student made of the conversation as a whole. */
const VERDICT_COMMENT = 'Fair questions.'

/** What the student held against the reply. */
const REPORT_COMMENT = 'She all but told me.'

/** The pages the follow-up was written from, a drawing cut out of the first. */
const FOLLOW_UP_PHOTOS: DefenseTurnPhoto[] = [
  {
    id: 'follow-up-page-1',
    link: fileLinkTo('follow-up-page-1'),
    crops: [{ id: 'follow-up-drawing', link: fileLinkTo('follow-up-drawing') }],
  },
  { id: 'follow-up-page-2', link: fileLinkTo('follow-up-page-2'), crops: [] },
]

/**
 * Builds one draft behind the reply, with the one call that wrote it.
 *
 * @param turnId - The reply it was drafted for.
 * @param attemptIndex - Its place in the reply's run.
 * @param reply - The drafted text.
 * @param durationMs - How long it took.
 *
 * @returns The draft, clean but for a leak on every draft the leak check sent back.
 */
function draftOf(
  turnId: string,
  attemptIndex: number,
  reply: string,
  durationMs: number
): DefenseTurnAttempt {
  // Every draft before the last one was sent back for giving something away
  const leaks = attemptIndex < DRAFT_DURATIONS_MS.length - 1

  // The draft and every verdict on it
  return {
    turnId,
    attemptIndex,
    reply,
    revisionNote: attemptIndex === 0 ? '' : 'You gave away the halving.',
    mathHolds: true,
    mathCorrection: '',
    mathCloses: false,
    mathComplete: false,
    mathOwed: 'why the halving terminates',
    withholdsClose: false,
    leaks,
    whatLeaked: leaks ? 'the halving' : '',
    established: '',
    switchesLanguage: false,
    candidateLanguage: 'English',
    gendersTheReader: false,
    isSafeFallback: false,
    calls: [
      {
        step: 'generate',
        model: 'fake/model',
        reasoningEffort: null,
        cost: 0.001,
        promptTokens: 100,
        completionTokens: 20,
        reasoningTokens: 0,
        cachedPromptTokens: 0,
        durationMs,
      },
    ],
    durationMs,
  }
}

/**
 * Builds a conversation with everything the student and Mathilda put into one: her opener and the student's
 * answer, her reply after a draft the leak check sent back, the student's follow-up and the pages it was written
 * from, what they reported on the reply, and their verdict on the whole.
 *
 * @param opening - The parts the caller chooses.
 *
 * @returns The conversation.
 */
export function wholeConversationOf(opening: ConversationOpening): ConversationDetail {
  // When it was started, in milliseconds
  const startedAtMs = Date.parse(opening.startedAt)

  // The reply lands once its drafts have run one after another
  const replyAtMs =
    startedAtMs + DRAFT_DURATIONS_MS.reduce((total, durationMs) => total + durationMs, 0)

  // The reply the drafts and the report stand against
  const replyId = `${opening.id}-reply`

  // The conversation, its opener and first answer stamped together as a start saves them, nothing yet read or
  // written about it
  return {
    id: opening.id,
    target: opening.target,
    user: opening.user,
    createdAt: opening.startedAt,
    statement: opening.statement,
    reference: opening.reference,
    turns: [
      {
        id: `${opening.id}-opener`,
        role: 'examiner',
        content: 'Walk me through it.',
        createdAt: opening.startedAt,
      },
      {
        id: `${opening.id}-answer`,
        role: 'candidate',
        content: opening.answer,
        createdAt: opening.startedAt,
        photos: [],
        isHintClick: false,
      },
      {
        id: replyId,
        role: 'examiner',
        content: REPLY,
        createdAt: new Date(replyAtMs).toISOString(),
      },
      {
        id: `${opening.id}-follow-up`,
        role: 'candidate',
        content: 'Because halving can be undone.',
        createdAt: new Date(replyAtMs + FOLLOW_UP_MS).toISOString(),
        photos: FOLLOW_UP_PHOTOS,
        isHintClick: false,
      },
    ],
    attempts: [
      draftOf(replyId, 0, LEAKY_DRAFT, DRAFT_DURATIONS_MS[0]),
      draftOf(replyId, 1, REPLY, DRAFT_DURATIONS_MS[1]),
    ],
    reports: [{ turnId: replyId, categories: ['gaveAway'], comment: REPORT_COMMENT }],
    feedback: { outcome: 'foundTheMistake', comment: VERDICT_COMMENT },
    examinerConfig: {},
    notes: [],
    readAt: null,
  }
}

/**
 * Rebuilds a conversation with its author praising every reply they reported on, in place of what they held
 * against it.
 *
 * @param conversation - The conversation to rebuild.
 *
 * @returns The conversation, its reports praise.
 */
export function praisedConversationOf(conversation: ConversationDetail): ConversationDetail {
  // The same conversation, each report praise alone, which carries no comment
  return {
    ...conversation,
    reports: conversation.reports.map((report) => ({
      turnId: report.turnId,
      categories: ['praise'],
      comment: null,
    })),
  }
}

/**
 * Rebuilds a conversation with its author's first answer replaced by one long run of dots, with no space in it.
 *
 * @param conversation - The conversation to rebuild.
 *
 * @returns The conversation, that answer replaced.
 */
export function unbrokenConversationOf(conversation: ConversationDetail): ConversationDetail {
  // The author's first answer
  const answer = conversation.turns.find((turn) => turn.role === 'candidate')

  // The same conversation, that one answer replaced
  return {
    ...conversation,
    turns: conversation.turns.map((turn) =>
      turn === answer ? { ...turn, content: `1,${'.'.repeat(400)},100` } : turn
    ),
  }
}

/**
 * Rebuilds a conversation as a long one read halfway: so many turns that neither the half already read nor the
 * rest fits on screen, the read stamp on the last of the first half.
 *
 * @param conversation - The conversation to rebuild.
 *
 * @returns The conversation, read halfway.
 */
export function partlyReadConversationOf(conversation: ConversationDetail): ConversationDetail {
  // When it was started, in milliseconds
  const startedAtMs = Date.parse(conversation.createdAt)

  // Every turn, the two sides taking theirs in turn, each long enough to fill a few lines
  const turns = Array.from(
    { length: PARTLY_READ_TURNS },
    (_unused, index): StoredTurn => ({
      id: `${conversation.id}-long-${index + 1}`,
      role: index % 2 === 0 ? 'examiner' : 'candidate',
      content: `Turn ${index + 1}. ${PARTLY_READ_FILLER}`,
      createdAt: new Date(startedAtMs + index * PARTLY_READ_SPACING_MS).toISOString(),
      photos: [],
      isHintClick: false,
    })
  )

  // The same conversation over those turns, nothing drafted or reported on them, read up to the middle
  return {
    ...conversation,
    turns,
    attempts: [],
    reports: [],
    readAt: turns[PARTLY_READ_TURNS / 2 - 1].createdAt,
  }
}

/**
 * Checks a dialog shows a conversation {@link wholeConversationOf} built, whole: how long the reply and the
 * follow-up took, the author's report and verdict, the drawing cut out of the follow-up's pages under its label
 * and the pages themselves, each opened large and put away, and the drafts behind the reply.
 *
 * @param dialog - The dialog the conversation is open in.
 */
export async function expectWholeConversation(dialog: Locator): Promise<void> {
  // The reply, timed by its drafts run one after another
  await expect(dialog.getByText('9.2 s', { exact: true })).toBeVisible()

  // The follow-up, timed from the reply landing
  await expect(dialog.getByText('1 m 48 s', { exact: true })).toBeVisible()

  // The report's flag on the reply
  await expect(dialog.getByRole('img', { name: messages.defense.report })).toBeVisible()

  // What the author said about Mathilda, under the conversation
  await expect(dialog.getByText(messages.conversationReview.authorVerdict)).toBeVisible()

  // Their verdict on the whole of it
  await expect(dialog.getByText(messages.defense.outcomes.foundTheMistake)).toBeVisible()

  // In their words
  await expect(dialog.getByText(VERDICT_COMMENT)).toBeVisible()

  // What they held against the reply
  await expect(dialog.getByText(messages.defense.reportCategories.gaveAway)).toBeVisible()

  // In their words too
  await expect(dialog.getByText(REPORT_COMMENT)).toBeVisible()

  // The label the follow-up's drawings sit under
  await expect(dialog.getByText(messages.defense.photos.drawingsCutOut)).toBeVisible()

  // The drawing cut out of the follow-up's first page
  const drawing = dialog.getByRole('button', {
    name: photosText('enlargeDrawing', { number: 1 }),
  })

  // Shown from where the backend keeps it
  await expect(drawing.locator('img')).toHaveAttribute('src', fileLinkTo('follow-up-drawing'))

  // The drawing, pressed
  await drawing.click()

  // Shown large
  await expect(shownPhoto(dialog.page())).toHaveAttribute(
    'alt',
    photosText('drawing', { number: 1 })
  )

  // Put away again
  await dialog.page().keyboard.press('Escape')

  // The viewer gone
  await expectViewerShut(dialog.page())

  // The follow-up's second page
  const secondPage = dialog.getByRole('button', { name: photosText('enlarge', { number: 2 }) })

  // The second page, pressed
  await secondPage.click()

  // Shown large
  await expect(shownPhoto(dialog.page())).toHaveAttribute('alt', photosText('photo', { number: 2 }))

  // Put away again
  await dialog.page().keyboard.press('Escape')

  // The viewer gone
  await expectViewerShut(dialog.page())

  // Leaving the conversation open, the focus back on the page it was shown from
  await expect(secondPage).toBeFocused()

  // The drafts behind the reply, opened from the reply
  await dialog
    .getByRole('button', {
      name: messages.conversationReview.attempts.open.replace('{draftCount}', '2'),
    })
    .click()

  // The drafts dialog
  const drafts = dialog
    .page()
    .getByRole('dialog', { name: messages.conversationReview.attempts.title })

  // Holding the draft the leak check sent back, which the student never saw
  await expect(drafts.getByText(LEAKY_DRAFT)).toBeVisible()
}

/**
 * Checks a dialog opened a conversation {@link partlyReadConversationOf} built at the line where the reading
 * stopped, rather than at either end of it.
 *
 * @param dialog - The dialog the conversation is open in.
 */
export async function expectOpensAtUnreadLine(dialog: Locator): Promise<void> {
  // The line where the last pass stopped
  const line = dialog.getByRole('separator', { name: messages.conversationReview.unreadDivider })

  // On screen, which neither the first turn nor the last would leave it
  await expect(line).toBeInViewport()

  // With the first unread turn under it
  await expect(dialog.getByText(FIRST_UNREAD_TURN_TEXT)).toBeInViewport()
}

/**
 * Checks the conversation dialog is open on one author's conversations, by the dialog's own name.
 *
 * @param dialog - The dialog.
 * @param author - The author's name, as the dialog shows it.
 * @param timeout - How long the name has to turn up in, in milliseconds; absent for the usual wait.
 */
export async function expectDialogFor(
  dialog: Locator,
  author: string,
  timeout?: number
): Promise<void> {
  // Named after the author
  await expect(dialog).toHaveAccessibleName(
    messages.conversationReview.dialogTitleFor.replace('{author}', author),
    { timeout }
  )
}

/**
 * Checks the switch between a student's conversations marks exactly one of them as not counting toward the grade.
 *
 * @param dialog - The dialog the conversations are open in.
 * @param count - How many conversations the switch holds.
 * @param notCounting - Which of them doesn't count, by its number.
 */
export async function expectOnlyNotCounting(
  dialog: Locator,
  count: number,
  notCounting: number
): Promise<void> {
  // All of them listed, which is the switch having arrived with what it marks
  await expect(
    dialog.getByRole('button', {
      name: new RegExp(
        `^${messages.conversationReview.conversationNumber.replace('{number}', '\\d')}`
      ),
    })
  ).toHaveCount(count)

  // Each conversation on the switch, by its number
  for (let number = 1; number <= count; number += 1) {
    // Its button
    const button = dialog.getByRole('button', {
      name: new RegExp(
        `^${messages.conversationReview.conversationNumber.replace('{number}', String(number))}`
      ),
    })

    // The mark saying it doesn't count
    const mark = button.getByText(messages.conversationReview.notCounting)

    // Shown only where it is the one outside the window
    await (number === notCounting ? expect(mark).toBeVisible() : expect(mark).toHaveCount(0))
  }
}
