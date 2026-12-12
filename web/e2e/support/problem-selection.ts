import type { Locator, Page, Route } from '@playwright/test'
import { createTranslator } from 'next-intl'

import type { CommentDto } from '@/components/features/comments/services/comment-api-types'
import type { ConversationDetail } from '@/components/features/conversation-review/model/conversation-detail'
import type { StoredTurn } from '@/components/features/defense/model/defense-types'
import { DETAIL_HEADING_ATTRIBUTE } from '@/components/features/problem-selection/hooks/use-open-detail'
import type { ProposalTab } from '@/components/features/problem-selection/model/selection-routes'
import {
  type Board,
  type BoardCycle,
  type BoardPickingForCycle,
  type BoardStage,
  type DifficultyScore,
  type Paper,
  type Proposal,
  type ProposalRating,
  type ReviewConversation,
  type SelectionData,
} from '@/components/features/problem-selection/model/selection-types'
import { assertNever } from '@/components/shared/utils/assert-never'
import { DAY_MS } from '@/components/shared/utils/time-units'

import messages from '../../messages/en.json'
import { gateReads } from './answer-gate'
import { answerJson, BACKEND_ORIGIN, refuse } from './backend-routes'
import { threadKey } from './comments'
import { SELECTION_PATH } from './competitions'
import { installConversationBackend } from './conversation-backend'
import type { HostedBackend } from './hosted-backend'
import { closeMenuFromKeyboard } from './interaction'
import {
  type AnswerSelectionRead,
  type SeenMemory,
  stubSelectionComments,
} from './selection-comments'
import { FINALIZATION_PATH, finalizationWrite } from './selection-finalization'
import { PROPOSAL_WRITE_PATH, proposalWrite, READER } from './selection-proposal-writes'
import type { RatingScales } from './selection-rating-writes'
import { SLOT_WRITE_PATH, slotWrite } from './selection-slot-writes'
import {
  type HeldSelection,
  MATHCOMPS_ORGANIZATION_SLUG,
  SELECTION_API_PATH,
  SELECTION_CATEGORIES,
  SELECTION_WRITE_REFUSALS,
  SelectionWriteRefused,
} from './selection-writes'
import { expect, SETTLE_TIMEOUT_MS } from './test'

/** How long a read gets to go out before a test is willing to say none did. */
export const LANDING_WINDOW_MS = 1_000

/**
 * A phone's screen, narrow enough that the board folds into a bar above the pool, and each card's Mathilda and Place
 * buttons into its menu.
 */
export const PHONE_VIEWPORT = { width: 390, height: 844 }

/** Where the backend answers the read of MathComps' selection. */
export const SELECTION_ENDPOINT = `${BACKEND_ORIGIN}${SELECTION_API_PATH}`

/** Where the backend answers a read of one conversation in full, short of the conversation's id. */
export const CONVERSATION_ENDPOINT = `${BACKEND_ORIGIN}/admin/defense/sessions/`

/** The copy the selection reads under. */
export const selectionCopy = messages.problemSelection

/** A function which fills the selection's copy with counts and names, the way the page does. */
export const selectionText = createTranslator({
  locale: 'en',
  messages,
  namespace: 'problemSelection',
})

/** A function which declines a counted noun with the number in front of it, the way the page does. */
export const pluralText = createTranslator({ locale: 'en', messages, namespace: 'plurals' })

/**
 * How many paragraphs a statement written out at length runs to, enough that a problem's own page scrolls well past
 * any spot a test leaves it at, on any machine, CI's runner included.
 */
const LONG_STATEMENT_PARAGRAPHS = 48

/** {@link BILINGUAL}'s statement in Slovak. */
export const SLOVAK_STATEMENT =
  'Na tabuli sú čísla od jeden do sto a dvaja hráči ich striedavo zotierajú.'

/** {@link BILINGUAL}'s hint, in English. */
export const HINT = 'Pair the numbers up.'

/** The line {@link BILINGUAL}'s grading note is written as. */
export const NOTE_LINE =
  'Needs a reason: why every pair is left with a number for the first player to erase.'

/** The paragraph an author adds to a problem's statement in revising it. */
export const REVISION = 'Revised: the two numbers left must also differ by more than one.'

/**
 * A problem's statement, paragraph after paragraph of the same erasing game.
 *
 * @param number - The number of the problem it states.
 * @param paragraphs - How many paragraphs it runs to.
 *
 * @returns The statement as markdown.
 */
function paragraphsOf(number: number, paragraphs: number): string {
  // Paragraph after paragraph of the same game, each saying which problem it belongs to
  return Array.from(
    { length: paragraphs },
    (_unused, index) =>
      `Part ${index + 1} of problem ${number}. A board holds the numbers from one to a hundred, and two ` +
      'players take turns erasing one of them until only two are left, the first player winning when ' +
      'those two are coprime.'
  ).join('\n\n')
}

/**
 * A problem's statement in a single paragraph, short enough that a desktop window draws every card of the pool at
 * once.
 *
 * @param number - The number of the problem it states.
 *
 * @returns The statement as markdown.
 */
function statementOf(number: number): string {
  // The game in one paragraph
  return paragraphsOf(number, 1)
}

/**
 * A problem's statement written out at length, {@link LONG_STATEMENT_PARAGRAPHS} paragraphs of the same game.
 *
 * @param number - The number of the problem it states.
 *
 * @returns The statement as markdown.
 */
function longStatementOf(number: number): string {
  // The game, paragraph after paragraph
  return paragraphsOf(number, LONG_STATEMENT_PARAGRAPHS)
}

/**
 * One problem in the selection, written in English alone and on offer, as most proposals start out.
 *
 * @param number - The number it is quoted by.
 * @param distinction - What sets the problem apart from one on offer in English alone.
 *
 * @returns The problem.
 */
function proposalNumbered(number: number, distinction: Partial<Proposal> = {}): Proposal {
  // The problem, its id built from its number so every problem gets its own, and whatever sets it apart laid on top
  return {
    id: `00000000-0000-4000-8000-${String(number).padStart(12, '0')}`,
    number,
    title: `Erasing game ${number}`,
    area: 'combinatorics',
    recommendedCategories: ['intermediate'],
    recommendedPapers: [],
    texts: { en: { statement: statementOf(number), solution: null, hints: [] } },
    originalLanguage: 'en',
    gradingNote: null,
    isSetAside: false,
    isUsed: false,
    ratings: [],
    ...distinction,
  }
}

/** A problem on offer, partway down the pool. */
export const OPENED = proposalNumbered(4)

/**
 * {@link OPENED} written out at length, so its own page scrolls, and so does the pool, the cards after it standing
 * far below the ones before.
 */
const OPENED_AT_LENGTH = proposalNumbered(OPENED.number, {
  texts: { en: { statement: longStatementOf(OPENED.number), solution: null, hints: [] } },
})

/** A problem written in Slovak as well, solved and hinted in English alone, with a grading note. */
export const BILINGUAL = proposalNumbered(2, {
  texts: {
    en: {
      statement: statementOf(2),
      solution: 'The first player pairs every number with its neighbour.',
      hints: [HINT],
    },
    sk: { statement: SLOVAK_STATEMENT, solution: null, hints: [] },
  },
  gradingNote: `- ${NOTE_LINE}`,
})

/** A problem proposed before anybody wrote its statement, in any language. */
export const UNWRITTEN = proposalNumbered(9, { texts: {}, originalLanguage: null })

/** {@link SLOVAK_ALONE}'s statement. */
export const SLOVAK_ALONE_STATEMENT =
  'Na kružnici leží sto bodov a dvaja hráči striedavo kreslia tetivy, ktoré sa nepretínajú.'

/** A problem written and solved in Slovak alone, the way the olympiad's proposers write them. */
export const SLOVAK_ALONE = proposalNumbered(10, {
  texts: {
    sk: {
      statement: SLOVAK_ALONE_STATEMENT,
      solution: 'Druhý hráč kreslí tetivu súmernú s tou, ktorú práve nakreslil prvý.',
      hints: [],
    },
  },
  originalLanguage: 'sk',
})

/** The pool's first problem. */
export const FIRST = proposalNumbered(1)

/** The problem the reviewers have set aside. */
export const SET_ASIDE = proposalNumbered(3, { isSetAside: true })

/**
 * A problem's texts written and solved in every language, as a round needs them.
 *
 * @param number - The number of the problem they belong to.
 *
 * @returns The texts.
 */
function textsInEveryLanguage(number: number): Proposal['texts'] {
  // A statement and a solution in each language
  return {
    en: {
      statement: statementOf(number),
      solution: 'Pair every number with the next one.',
      hints: [],
    },
    sk: { statement: 'Hra so zotieraním čísel.', solution: 'Spárujte susedné čísla.', hints: [] },
    cs: { statement: 'Hra se škrtáním čísel.', solution: 'Spárujte sousední čísla.', hints: [] },
  }
}

/** A problem written and solved in every language, which no round would refuse. */
export const READY = proposalNumbered(5, { texts: textsInEveryLanguage(5) })

/** {@link READY} once its Czech solution has been taken away, which a round would refuse. */
const READY_WITHOUT_CZECH_SOLUTION: Proposal = {
  ...READY,
  texts: { ...READY.texts, cs: { ...READY.texts.cs!, solution: null } },
}

/** The pool's one geometry problem, recommended for the advanced category alone. */
export const GEOMETRY = proposalNumbered(6, {
  area: 'geometry',
  recommendedCategories: ['advanced'],
})

/** The problem a round has taken, written and solved in every language as the round needed it. */
export const USED = proposalNumbered(7, { isUsed: true, texts: textsInEveryLanguage(7) })

/** The username of the reviewer besides the reader who rated {@link ALGEBRA}. */
export const OTHER_RATER = 'Martin'

/**
 * A rating {@link OTHER_RATER} gave.
 *
 * @param beauty - The beauty given; null for none.
 * @param difficulties - The difficulty given on each scale scored, in the order the scales run.
 *
 * @returns The rating.
 */
function ratingByOtherRater(
  beauty: number | null,
  difficulties: DifficultyScore[]
): ProposalRating {
  // The rating, from a reviewer who is not the reader
  return {
    rater: { id: 'other-rater', username: OTHER_RATER, email: null },
    isOwn: false,
    beauty,
    difficulties,
  }
}

/**
 * The pool's one algebra problem, recommended for the elementary category and the intermediate one, rated by
 * {@link OTHER_RATER} on its beauty alone and by {@link READER} on its beauty and its difficulty.
 */
export const ALGEBRA = proposalNumbered(8, {
  area: 'algebra',
  recommendedCategories: ['elementary', 'intermediate'],
  ratings: [
    ratingByOtherRater(3.5, []),
    { rater: READER, isOwn: true, beauty: 5, difficulties: [{ category: null, score: 2 }] },
  ],
})

/** Every problem the selection holds, lowest number first, {@link SET_ASIDE} and {@link USED} among them. */
const SELECTION: Proposal[] = [
  FIRST,
  BILINGUAL,
  SET_ASIDE,
  OPENED,
  READY,
  GEOMETRY,
  USED,
  ALGEBRA,
  UNWRITTEN,
]

/**
 * The ratings {@link OTHER_RATER} has given since the selection was first read, besides {@link ALGEBRA}'s, by the
 * problem rated.
 */
const LATER_RATINGS = new Map<Proposal, ProposalRating[]>([
  [BILINGUAL, [ratingByOtherRater(5, [])]],
  [GEOMETRY, [ratingByOtherRater(3, [{ category: null, score: 5 }])]],
])

/** Every problem the selection holds once {@link OTHER_RATER} has given {@link LATER_RATINGS}. */
const RATED_SELECTION: Proposal[] = SELECTION.map((proposal) => ({
  ...proposal,
  ratings: LATER_RATINGS.get(proposal) ?? proposal.ratings,
}))

/** The highest beauty and difficulty in an organization rating one difficulty. */
export const STANDARD_TOP = 5

/** The highest beauty in an organization rating a difficulty per category. */
export const PER_CATEGORY_BEAUTY_TOP = 4

/** The highest difficulty on each category's scale, in an organization rating a difficulty per category. */
export const PER_CATEGORY_DIFFICULTY_TOP = 6

/**
 * The scales of an organization rating one difficulty, as MathComps does: the beauty and the difficulty each up to
 * {@link STANDARD_TOP}.
 */
const STANDARD_SCALES: RatingScales = {
  beautyTop: STANDARD_TOP,
  ratesDifficultyPerCategory: false,
  difficultyTop: STANDARD_TOP,
}

/**
 * The scales of an organization rating a difficulty per category: the beauty up to {@link PER_CATEGORY_BEAUTY_TOP},
 * and a scale per category up to {@link PER_CATEGORY_DIFFICULTY_TOP}, in the order the categories run. Both tops
 * differ from {@link STANDARD_TOP}, so a bar shows whether it reads the top it is sent.
 */
const PER_CATEGORY_SCALES: RatingScales = {
  beautyTop: PER_CATEGORY_BEAUTY_TOP,
  ratesDifficultyPerCategory: true,
  difficultyTop: PER_CATEGORY_DIFFICULTY_TOP,
}

/**
 * Every rating in an organization rating a difficulty per category, by the problem rated. {@link OTHER_RATER} rates
 * {@link ALGEBRA}'s beauty and the intermediate category's difficulty, and {@link READER} its beauty and the elementary
 * category's and C's. {@link OTHER_RATER} rates {@link GEOMETRY}'s beauty and the advanced category's and C's.
 */
const PER_CATEGORY_RATINGS = new Map<Proposal, ProposalRating[]>([
  [
    ALGEBRA,
    [
      ratingByOtherRater(3.5, [{ category: 'intermediate', score: 4 }]),
      {
        rater: READER,
        isOwn: true,
        beauty: 3,
        difficulties: [
          { category: 'elementary', score: 2 },
          { category: 'C', score: 5 },
        ],
      },
    ],
  ],
  [
    GEOMETRY,
    [
      ratingByOtherRater(3, [
        { category: 'advanced', score: 5 },
        { category: 'C', score: 6 },
      ]),
    ],
  ],
])

/** Every problem the selection holds, rated as {@link PER_CATEGORY_RATINGS} has it and otherwise by nobody. */
const RATED_PER_CATEGORY_SELECTION: Proposal[] = SELECTION.map((proposal) => ({
  ...proposal,
  ratings: PER_CATEGORY_RATINGS.get(proposal) ?? [],
}))

/**
 * Every problem the pool offers, lowest number first: each one in the selection neither set aside nor taken by a
 * round.
 */
const ON_OFFER = [FIRST, BILINGUAL, OPENED, READY, GEOMETRY, ALGEBRA, UNWRITTEN]

/** How many problems the pool offers. */
export const ON_OFFER_COUNT = ON_OFFER.length

/**
 * One paper on a board, its slots naming their problems by id as the backend sends them.
 *
 * @param index - Which of the fake's papers it is, which its id is built from.
 * @param name - What the paper is called.
 * @param category - The category it fills, by name; null for none.
 * @param slots - The problem in each slot, null where the slot stands empty.
 *
 * @returns The paper.
 */
function paperOf(
  index: number,
  name: string,
  category: string | null,
  slots: (Proposal | null)[]
): Paper {
  // The paper, its id built from its index so every paper gets its own
  return {
    id: `00000000-0000-4000-8000-a${String(index).padStart(11, '0')}`,
    name,
    category,
    slots: slots.map((proposal) => proposal?.id ?? null),
  }
}

/**
 * A cycle whose rounds open the given number of days after the test runs, with where a board stands against it.
 *
 * @param name - What it is called.
 * @param days - How many days from now its rounds open.
 * @param stage - Where the board stands against it.
 *
 * @returns The cycle.
 */
function cycleOf(name: string, days: number, stage: BoardStage): BoardCycle {
  // The cycle, opening that many days on
  return { name, opensAt: new Date(Date.now() + days * DAY_MS).toISOString(), stage }
}

/** November's cycle, opening in five weeks, which {@link FULL_DRAFT} can be finalized into. */
export const NOVEMBER = cycleOf('November', 35, 'finalizable')

/**
 * The oldest board, finalized into October's rounds. Its paper's slots are what the round took, so
 * {@link USED} is there and no slot stands empty, the way the backend reads a finalized board off its rounds.
 */
export const FINALIZED_BOARD: BoardPickingForCycle = {
  id: '00000000-0000-4000-8000-b00000000001',
  name: 'October 2026',
  papers: [paperOf(1, 'Elementary', 'elementary', [USED])],
  cycle: cycleOf('October', 7, 'finalized'),
}

/**
 * The first draft, picking for December's cycle and finalizable into it: {@link FIRST} in E1, {@link READY} in I2,
 * and the advanced paper still empty.
 */
export const DRAFT_BOARD: BoardPickingForCycle = {
  id: '00000000-0000-4000-8000-b00000000002',
  name: 'November 2026',
  papers: [
    paperOf(2, 'Elementary', 'elementary', [FIRST, null, null]),
    paperOf(3, 'Intermediate', 'intermediate', [null, READY, null]),
    paperOf(4, 'Advanced', 'advanced', [null, null, null]),
  ],
  cycle: cycleOf('December', 63, 'finalizable'),
}

/**
 * A draft after {@link DRAFT_BOARD}: {@link READY}, which that board holds too, {@link GEOMETRY}, and
 * {@link SET_ASIDE} in a C paper, whose category no hosted round runs. So the draft can't be finalized into the
 * Winter cycle it picks for.
 */
export const LATER_DRAFT: BoardPickingForCycle = {
  id: '00000000-0000-4000-8000-b00000000003',
  name: 'December 2026',
  papers: [
    paperOf(5, 'Elementary', 'elementary', [READY, null]),
    paperOf(6, 'Advanced', 'advanced', [GEOMETRY, null]),
    paperOf(7, 'Spare', 'C', [null, SET_ASIDE]),
  ],
  cycle: cycleOf('Winter', 49, 'unfinalizable'),
}

/** The boards most replies hold, oldest first as the backend sends them, the finalized one ahead of the drafts. */
const BOARDS: Board[] = [FINALIZED_BOARD, DRAFT_BOARD, LATER_DRAFT]

/**
 * A draft older than {@link LATER_DRAFT} whose one paper is full, {@link READY} in it, ready to be finalized into
 * {@link NOVEMBER}'s rounds.
 */
export const FULL_DRAFT: BoardPickingForCycle = {
  id: '00000000-0000-4000-8000-b00000000004',
  name: 'Autumn 2026',
  papers: [paperOf(8, 'Elementary', 'elementary', [READY])],
  cycle: NOVEMBER,
}

/** {@link FULL_DRAFT} once an import filled {@link NOVEMBER}'s rounds, so it can no longer be finalized. */
const FULL_DRAFT_UNFINALIZABLE: BoardPickingForCycle = {
  ...FULL_DRAFT,
  cycle: { ...NOVEMBER, stage: 'unfinalizable' },
}

/**
 * {@link FULL_DRAFT} finalized into {@link NOVEMBER}'s rounds, its slot now the round's problem.
 */
export const FULL_DRAFT_FINALIZED: BoardPickingForCycle = {
  ...FULL_DRAFT,
  cycle: { ...NOVEMBER, stage: 'finalized' },
}

/** {@link FULL_DRAFT} finalized into {@link NOVEMBER}'s rounds, which have opened since. */
export const FULL_DRAFT_OPENED: BoardPickingForCycle = {
  ...FULL_DRAFT,
  cycle: { ...NOVEMBER, opensAt: new Date(Date.now() - DAY_MS).toISOString(), stage: 'opened' },
}

/** A paper with no category, for a competition that runs at no level, its three slots empty. */
export const SCHOOL_PAPER = paperOf(9, 'School A', null, [null, null, null])

/**
 * A draft picking for a cycle whose one competition runs at no level, so its one paper, {@link SCHOOL_PAPER}, fills
 * no category.
 */
const SCHOOL_DRAFT: BoardPickingForCycle = {
  id: '00000000-0000-4000-8000-b00000000005',
  name: 'School 2026',
  papers: [SCHOOL_PAPER],
  cycle: cycleOf('School A', 5, 'finalizable'),
}

/** {@link LATER_DRAFT} once {@link FULL_DRAFT}'s round has taken {@link READY}, which leaves every draft it stood on. */
const LATER_DRAFT_WITHOUT_READY: Board = {
  ...LATER_DRAFT,
  papers: LATER_DRAFT.papers.map((paper) => ({
    ...paper,
    slots: paper.slots.map((slot) => (slot === READY.id ? null : slot)),
  })),
}

/** {@link OPENED} as its author revised it, written out at length with a paragraph added at the end. */
const REVISED = proposalNumbered(OPENED.number, {
  texts: {
    en: {
      statement: `${longStatementOf(OPENED.number)}\n\n${REVISION}`,
      solution: null,
      hints: [],
    },
  },
})

/**
 * The selection as a later read brings it: {@link REVISED} in place of {@link OPENED}, and {@link FIRST} set aside.
 */
const LATER_SELECTION = SELECTION.map((proposal) => {
  // The problem its author revised meanwhile
  if (proposal === OPENED) return REVISED

  // The problem another reviewer set aside meanwhile
  if (proposal === FIRST) return { ...FIRST, isSetAside: true }

  // Every other problem as it was
  return proposal
})

/**
 * {@link BILINGUAL} as its author revised it in English, with a paragraph added at the end, its Slovak statement
 * left as it was.
 */
const BILINGUAL_REVISED: Proposal = {
  ...BILINGUAL,
  texts: {
    ...BILINGUAL.texts,
    en: { ...BILINGUAL.texts.en!, statement: `${statementOf(BILINGUAL.number)}\n\n${REVISION}` },
  },
}

/**
 * The pool's address with {@link DRAFT_BOARD} on screen, the board most replies put there first. The parameter is
 * written out rather than imported, since links already shared carry this exact name.
 */
export const POOL_ADDRESS = `${SELECTION_PATH}?board=${DRAFT_BOARD.id}`

/**
 * The address a link to {@link OPENED} carries with {@link DRAFT_BOARD} on screen, its parameter written out for the
 * reason {@link POOL_ADDRESS} gives.
 */
export const OPENED_ADDRESS = `${POOL_ADDRESS}&problem=${OPENED.id}`

/** The reviewer who argued {@link OPENED} with Mathilda most recently, and wrote into its discussion. */
export const REVIEWER = 'Zuzana'

/** What {@link REVIEWER} argued about {@link OPENED}. */
export const ARGUED =
  'The second player mirrors every move, so the two numbers left are always neighbours.'

/** {@link OPENED}'s statement as it stood before its author revised it into the one the selection holds. */
const EARLIER_STATEMENT =
  'A board holds the numbers from one to fifty, and two players take turns erasing one of them.'

/** What a reviewer with no username argued about {@link EARLIER_STATEMENT}. */
export const ARGUED_EARLIER = 'Erasing the odd numbers first leaves only even ones.'

/** The solution every conversation about a problem is judged against. */
export const REFERENCE =
  'The second player pairs every number with its neighbour and answers inside the pair.'

/** The account of the reviewer holding every conversation with Mathilda the test has through the chat. */
const CHATTING_REVIEWER_ID = 'user_chatting'

/**
 * One thing said in a conversation with Mathilda.
 *
 * @param id - The turn's id.
 * @param role - Who said it.
 * @param content - What was said.
 * @param createdAt - When it was said, as an ISO-8601 string.
 *
 * @returns The turn, as the backend stores it.
 */
function turnOf(
  id: string,
  role: StoredTurn['role'],
  content: string,
  createdAt: string
): StoredTurn {
  // The turn as the backend stores it, typed and sent with no photos
  return { id, role, content, createdAt, photos: [], isHintClick: false }
}

/**
 * Everything said in one conversation with Mathilda about a problem, and the statement it was said against.
 */
type HeldTranscript = {
  /** The statement as it stood when the conversation started. */
  savedStatement: string
  /** Everything said, in order. */
  turns: StoredTurn[]
}

/**
 * A conversation a reviewer held with Mathilda about a problem, as the backend keeps it.
 */
type HeldConversation = Pick<ReviewConversation, 'id' | 'proposalId' | 'author' | 'startedAt'> & {
  /** The statement it was argued against, and everything said. */
  transcript: HeldTranscript
}

/** {@link REVIEWER}'s conversation about {@link OPENED}, argued against the statement it has now. */
export const RECENT: HeldConversation = {
  id: '00000000-0000-4000-8000-c00000000001',
  proposalId: OPENED.id,
  author: { id: 'user_zuzana', username: REVIEWER, email: 'zuzana@example.com' },
  startedAt: '2026-09-28T10:00:00.000Z',
  transcript: {
    savedStatement: statementOf(OPENED.number),
    turns: [
      turnOf('t-recent-1', 'examiner', 'Tell me how you got there.', '2026-09-28T10:00:00.000Z'),
      turnOf('t-recent-2', 'candidate', ARGUED, '2026-09-28T10:01:00.000Z'),
      turnOf('t-recent-3', 'examiner', 'Why are they neighbours?', '2026-09-28T10:02:00.000Z'),
    ],
  },
}

/** What {@link REVIEWER} argued about {@link OPENED} the first time she talked to Mathilda about it. */
export const ARGUED_FIRST =
  'The first player can always answer, so the second never gets the last move.'

/**
 * {@link REVIEWER}'s first conversation about {@link OPENED}, held between {@link EARLIER} and {@link RECENT}. Left
 * out of what the backend keeps unless a test adds it, so only that test sees one reviewer holding two.
 */
export const FIRST_OF_TWO: HeldConversation = {
  id: '00000000-0000-4000-8000-c00000000003',
  proposalId: OPENED.id,
  author: { id: 'user_zuzana', username: REVIEWER, email: 'zuzana@example.com' },
  startedAt: '2026-09-20T10:00:00.000Z',
  transcript: {
    savedStatement: statementOf(OPENED.number),
    turns: [
      turnOf('t-first-1', 'examiner', 'Tell me how you got there.', '2026-09-20T10:00:00.000Z'),
      turnOf('t-first-2', 'candidate', ARGUED_FIRST, '2026-09-20T10:01:00.000Z'),
    ],
  },
}

/**
 * A conversation about {@link OPENED} held by a reviewer with neither a username nor an address, argued against its
 * earlier statement.
 */
export const EARLIER: HeldConversation = {
  id: '00000000-0000-4000-8000-c00000000002',
  proposalId: OPENED.id,
  author: { id: 'user_nameless', username: null, email: null },
  startedAt: '2026-09-14T09:00:00.000Z',
  transcript: {
    savedStatement: EARLIER_STATEMENT,
    turns: [
      turnOf('t-earlier-1', 'examiner', 'Tell me how you got there.', '2026-09-14T09:00:00.000Z'),
      turnOf('t-earlier-2', 'candidate', ARGUED_EARLIER, '2026-09-14T09:01:00.000Z'),
    ],
  },
}

/** What {@link REVIEWER} wrote into {@link OPENED}'s discussion. */
export const OPENED_COMMENT: CommentDto = {
  id: '00000000-0000-4000-8000-d00000000001',
  author: { id: 'user_zuzana', name: REVIEWER, avatarUrl: null },
  content: 'Fits the intermediate paper, with a hint for the last part.',
  fileLinks: {},
  createdAt: '2026-09-29T08:00:00.000Z',
  editedAt: null,
  isDeleted: false,
  reactions: [],
  replies: [],
}

/**
 * What the backend behind the selection keeps besides the problems, which every read about them answers out of.
 */
type SelectionMemory = {
  /** Whether the organization's problems need a text in every language; false where any one will do. */
  needsEveryLanguage: boolean
  /** The names of the categories the reader leads, the only ones whose papers their slot writes change. */
  leadCategories: string[]
  /** The conversations reviewers held with Mathilda before the test began, as many as are still held. */
  conversations: HeldConversation[]
  /** Each of the selection's discussions, by {@link threadKey}, oldest comment first. */
  discussions: Map<string, CommentDto[]>
  /** How far the reader has seen the discussions, and every mark the app wrote. */
  seen: SeenMemory
  /** The backend the chat with Mathilda talks to, whose conversations are held as well; null where none is. */
  chat: HostedBackend | null
}

/**
 * What the backend keeps as a test begins: an organization needing every language, a reader leading every one of its
 * categories that is a hosted level, {@link RECENT} and {@link EARLIER} about {@link OPENED}, and
 * {@link OPENED_COMMENT} under it, no discussion seen yet.
 *
 * @param chat - The backend the chat with Mathilda talks to; null where the test talks to her nowhere.
 *
 * @returns The memory, for the test to change as it goes.
 */
export function rememberedSelection(chat: HostedBackend | null): SelectionMemory {
  // The memory, fresh for each test so nothing one writes reaches the next
  return {
    needsEveryLanguage: true,
    leadCategories: SELECTION_CATEGORIES.filter((category) => category.hostedCategory !== null).map(
      (category) => category.name
    ),
    conversations: [RECENT, EARLIER],
    discussions: new Map([[threadKey('Proposal', OPENED.id), [OPENED_COMMENT]]]),
    seen: { marks: new Map(), writes: [] },
    chat,
  }
}

/**
 * Every conversation the backend holds about a problem still in the selection, the ones held through the chat
 * included.
 *
 * @param memory - What the backend keeps.
 * @param proposals - Every problem the selection holds.
 *
 * @returns The conversations, in no particular order.
 */
function heldConversations(memory: SelectionMemory, proposals: Proposal[]): HeldConversation[] {
  // Each conversation held through the chat, by a reviewer with neither a username nor an address, as the ambient
  // profile has it
  const chatted = proposals.flatMap((proposal) =>
    (memory.chat?.sessionsAbout(proposal.id) ?? []).map(
      (session): HeldConversation => ({
        id: session.id,
        proposalId: proposal.id,
        author: { id: CHATTING_REVIEWER_ID, username: null, email: null },
        // Started on Mathilda's greeting, which every conversation opens with
        startedAt: session.turns[0]!.createdAt,
        transcript: { savedStatement: session.statement, turns: session.turns },
      })
    )
  )

  // The conversations held through the chat and before the test, where the selection still holds the problem
  return [...memory.conversations, ...chatted].filter((conversation) =>
    proposals.some((proposal) => proposal.id === conversation.proposalId)
  )
}

/**
 * The selection as the backend reads it: the organization's categories and the scales it rates on, the categories
 * the reader leads, the problems, the boards, every conversation held about the problems in the shape the list of
 * them takes, and the languages the problems need.
 *
 * @param memory - What the backend keeps.
 * @param held - The problems and the boards the backend holds.
 * @param scales - The scales the organization rates on.
 *
 * @returns The selection.
 */
function selectionOf(
  memory: SelectionMemory,
  { proposals, boards }: HeldSelection,
  scales: RatingScales
): SelectionData {
  // Each conversation listed, with how much was said and whether the statement it was argued against is
  // gone from the problem in every language
  const conversations = heldConversations(memory, proposals).map(
    ({ id, proposalId, author, startedAt, transcript }): ReviewConversation => ({
      id,
      proposalId,
      author,
      startedAt,
      messageCount: transcript.turns.length,
      hasOlderStatement: !proposals.some(
        (proposal) =>
          proposal.id === proposalId &&
          Object.values(proposal.texts).some(
            (text) => text?.statement === transcript.savedStatement
          )
      ),
    })
  )

  // The categories, the scales, the reader's lead categories, the problems, the boards, the conversations newest
  // first, and the languages the problems need
  return {
    categories: SELECTION_CATEGORIES,
    ...scales,
    leadCategories: memory.leadCategories,
    proposals,
    boards,
    conversations: conversations.sort((first, second) =>
      second.startedAt.localeCompare(first.startedAt)
    ),
    needsEveryLanguage: memory.needsEveryLanguage,
  }
}

/**
 * One conversation about a problem in full, as the conversation dialog reads it: argued against the statement it
 * was held on and judged against {@link REFERENCE}, with nothing yet reported, read or written about it.
 *
 * @param held - The conversation.
 * @param proposal - The problem it was about.
 *
 * @returns The conversation in full.
 */
function conversationInFullOf(held: HeldConversation, proposal: Proposal): ConversationDetail {
  // Everything the dialog reads about it
  return {
    id: held.id,
    target: {
      kind: 'proposal',
      problemId: proposal.id,
      organizationSlug: MATHCOMPS_ORGANIZATION_SLUG,
      slug: `proposal-${proposal.number}`,
      number: proposal.number,
      title: proposal.title,
    },
    user: held.author,
    createdAt: held.startedAt,
    statement: held.transcript.savedStatement,
    reference: REFERENCE,
    turns: held.transcript.turns,
    attempts: [],
    reports: [],
    feedback: null,
    examinerConfig: {},
    notes: [],
    readAt: null,
  }
}

/**
 * Whether an address is one a slot write goes to.
 *
 * @param url - The address.
 *
 * @returns True for a slot's own address or its move address, on the backend.
 */
export function isSlotWrite(url: URL): boolean {
  // The backend's, and shaped like a slot's
  return url.origin === BACKEND_ORIGIN && SLOT_WRITE_PATH.test(url.pathname)
}

/**
 * Whether an address is one a proposal write goes to.
 *
 * @param url - The address.
 *
 * @returns True for an address {@link PROPOSAL_WRITE_PATH} matches, on the backend.
 */
export function isProposalWrite(url: URL): boolean {
  // The backend's, and shaped like a proposal's
  return url.origin === BACKEND_ORIGIN && PROPOSAL_WRITE_PATH.test(url.pathname)
}

/**
 * Whether an address is one a finalization goes to.
 *
 * @param url - The address.
 *
 * @returns True for a board's finalization address, on the backend.
 */
export function isFinalization(url: URL): boolean {
  // The backend's, and shaped like a board's finalization
  return url.origin === BACKEND_ORIGIN && FINALIZATION_PATH.test(url.pathname)
}

/**
 * How the backend answers the selection's read.
 */
type SelectionReply =
  /** With every problem in the selection, and every conversation held about one. */
  | 'selection'
  /** With every problem in the selection, {@link OPENED} written out at length, and the conversations about them. */
  | 'openedAtLength'
  /** With every problem as a later read finds them, and the conversations about them. */
  | 'later'
  /** With every problem in the selection, one of them revised in English, and the conversations about them. */
  | 'revisedInEnglish'
  /**
   * With every problem in the selection, {@link LATER_RATINGS} among their ratings, and the conversations about
   * them.
   */
  | 'rated'
  /**
   * With every problem in the selection rated as {@link PER_CATEGORY_RATINGS} has it, for an organization rating a
   * difficulty per category, and the conversations about them.
   */
  | 'ratedPerCategory'
  /** With every problem in the selection, and {@link FULL_DRAFT} ahead of {@link LATER_DRAFT} as the only boards. */
  | 'fullDraft'
  /** With {@link FULL_DRAFT} finalized meanwhile, its round having taken {@link READY}. */
  | 'fullDraftFinalized'
  /** With {@link FULL_DRAFT} finalized meanwhile and its rounds opened since. */
  | 'fullDraftOpened'
  /** As {@link FULL_DRAFT} first reads, but for {@link READY}'s Czech solution, taken away meanwhile. */
  | 'fullDraftIncomplete'
  /** As {@link FULL_DRAFT} first reads, but for {@link NOVEMBER}'s rounds, which an import filled meanwhile. */
  | 'novemberFilled'
  /** With every problem in the selection but {@link OPENED}, which another reviewer deleted meanwhile. */
  | 'openedDeleted'
  /** With every problem in the selection and {@link SLOVAK_ALONE}. */
  | 'slovakAlone'
  /** With every problem in the selection, and {@link SCHOOL_DRAFT} as the only board. */
  | 'schoolDraft'
  /** Refused with the code an account off the MathComps organization's list earns. */
  | 'forbidden'
  /** Refused for good with no code at all, as an address the backend does not serve is. */
  | 'failure'

/**
 * Everything the backend holds while it answers the selection's read a given way, before the test writes anything.
 *
 * @param reply - How the read is answered.
 *
 * @returns What the backend holds.
 */
function selectionHeldAt(reply: SelectionReply): HeldSelection {
  switch (reply) {
    // Every problem and board as first read, which a refusal or a failure of the read leaves as it stands
    case 'selection':
    case 'forbidden':
    case 'failure':
      return { proposals: SELECTION, boards: BOARDS }

    // Every problem as first read, but for the one written out at length
    case 'openedAtLength':
      return {
        proposals: SELECTION.map((proposal) => (proposal === OPENED ? OPENED_AT_LENGTH : proposal)),
        boards: BOARDS,
      }

    // Every problem as a later read finds them, one revised and another set aside
    case 'later':
      return { proposals: LATER_SELECTION, boards: BOARDS }

    // Every problem as first read, but for the one revised in English
    case 'revisedInEnglish':
      return {
        proposals: SELECTION.map((proposal) =>
          proposal === BILINGUAL ? BILINGUAL_REVISED : proposal
        ),
        boards: BOARDS,
      }

    // Every problem as first read, but for the ratings given since
    case 'rated':
      return { proposals: RATED_SELECTION, boards: BOARDS }

    // Every problem as first read, but rated on the difficulty of each category
    case 'ratedPerCategory':
      return { proposals: RATED_PER_CATEGORY_SELECTION, boards: BOARDS }

    // Every problem as first read, and the full draft ahead of the later one
    case 'fullDraft':
      return { proposals: SELECTION, boards: [FULL_DRAFT, LATER_DRAFT] }

    // The full draft as first read, its ready problem lacking a Czech solution since
    case 'fullDraftIncomplete':
      return {
        ...selectionHeldAt('fullDraft'),
        proposals: SELECTION.map((proposal) =>
          proposal === READY ? READY_WITHOUT_CZECH_SOLUTION : proposal
        ),
      }

    // The full draft as first read, the cycle it picks for filled since
    case 'novemberFilled':
      return { proposals: SELECTION, boards: [FULL_DRAFT_UNFINALIZABLE, LATER_DRAFT] }

    // Every problem as first read, and the one written in Slovak alone
    case 'slovakAlone':
      return { proposals: [...SELECTION, SLOVAK_ALONE], boards: BOARDS }

    // Every problem, and the draft whose one paper has no category as the only board
    case 'schoolDraft':
      return { proposals: SELECTION, boards: [SCHOOL_DRAFT] }

    // Every problem as first read but the deleted one, which no board held
    case 'openedDeleted':
      return {
        proposals: SELECTION.filter((proposal) => proposal !== OPENED),
        boards: BOARDS,
      }

    // The full draft finalized, its round having taken the ready problem, which has left the later draft
    case 'fullDraftFinalized':
      return {
        proposals: SELECTION.map((proposal) =>
          proposal === READY ? { ...READY, isUsed: true } : proposal
        ),
        boards: [FULL_DRAFT_FINALIZED, LATER_DRAFT_WITHOUT_READY],
      }

    // The full draft finalized and its rounds opened
    case 'fullDraftOpened':
      return {
        ...selectionHeldAt('fullDraftFinalized'),
        boards: [FULL_DRAFT_OPENED, LATER_DRAFT_WITHOUT_READY],
      }

    // Every reply is handled above
    default:
      return assertNever(reply)
  }
}

/**
 * The scales the organization rates on while the backend answers the selection's read a given way: the ones the
 * reply's ratings are given on.
 *
 * @param reply - How the read is answered.
 *
 * @returns The scales.
 */
function scalesAt(reply: SelectionReply): RatingScales {
  // The scales by how the read is answered
  switch (reply) {
    // A difficulty per category
    case 'ratedPerCategory':
      return PER_CATEGORY_SCALES

    // One difficulty
    case 'selection':
    case 'openedAtLength':
    case 'later':
    case 'revisedInEnglish':
    case 'rated':
    case 'fullDraft':
    case 'fullDraftFinalized':
    case 'fullDraftOpened':
    case 'fullDraftIncomplete':
    case 'novemberFilled':
    case 'openedDeleted':
    case 'slovakAlone':
    case 'schoolDraft':
    case 'forbidden':
    case 'failure':
      return STANDARD_SCALES

    // Every reply is handled above
    default:
      return assertNever(reply)
  }
}

/**
 * A function which has the backend hold what a reply says, as other reviewers would have left it, and answer
 * every read of the selection with that reply from then on. The test's own writes to the selection so far are undone
 * with it, while the comments written stay.
 *
 * @param reply - How every read is answered from then on.
 */
type AnswerSelectionWith = (reply: SelectionReply) => void

/**
 * Stands in for the selection's backend: the selection's read, with a reply the test can change midway, the writes
 * to the boards' slots and the proposals and the finalizations, which change what later reads find, the
 * conversations it lists read out in full and marked read, and the selection's discussions with their counts. The
 * chat in its memory, where there is one, reads the problems' statements from what the backend holds.
 *
 * @param page - The page to answer the selection's calls on.
 * @param firstReply - How the reads are answered until the test says otherwise.
 * @param memory - What the backend keeps besides the problems.
 *
 * @returns A function which changes how the reads are answered from then on.
 */
export async function stubSelection(
  page: Page,
  firstReply: SelectionReply,
  memory: SelectionMemory = rememberedSelection(null)
): Promise<AnswerSelectionWith> {
  // How every read is answered right now
  let reply = firstReply

  // What the backend holds right now, which the writes change
  let stored = selectionHeldAt(firstReply)

  // The chat reading each problem's statements as the backend holds them right now, so a revision reaches it too
  memory.chat?.statementsFrom((problemId) => {
    // The problem, absent where the selection does not hold it
    const proposal = stored.proposals.find((candidate) => candidate.id === problemId)

    // The problem's statement in each language it is written in
    return Object.fromEntries(
      Object.entries(proposal?.texts ?? {}).flatMap(([locale, text]) =>
        text === undefined ? [] : [[locale, text.statement]]
      )
    )
  })

  // A function which answers a read of the selection's the way the test last asked for
  const answerRead: AnswerSelectionRead = (route, read) => {
    // Answered the way the test last asked for
    switch (reply) {
      // What the read reads
      case 'selection':
      case 'openedAtLength':
      case 'later':
      case 'revisedInEnglish':
      case 'rated':
      case 'ratedPerCategory':
      case 'fullDraft':
      case 'fullDraftFinalized':
      case 'fullDraftOpened':
      case 'fullDraftIncomplete':
      case 'novemberFilled':
      case 'openedDeleted':
      case 'slovakAlone':
      case 'schoolDraft':
        return answerJson(route, 200, read())

      // Refused, in the shape the backend writes an authorization failure as
      case 'forbidden':
        return refuse(route, 403, 'Forbidden')

      // Refused, with nothing to say why
      case 'failure':
        return route.fulfill({ status: 404 })

      // Every reply is handled above
      default:
        return assertNever(reply)
    }
  }

  // Stand in for the read: every problem and board the backend holds, with the conversations held about the
  // problems
  await page.route(SELECTION_ENDPOINT, (route) =>
    answerRead(route, () => selectionOf(memory, stored, scalesAt(reply)))
  )

  // Each conversation in full, which is read only once somebody opens it, as long as the selection still holds its
  // problem, and the read marks opening one leaves, nobody graded on any of them
  await installConversationBackend(
    page,
    () => {
      // The problems the selection holds
      const { proposals } = stored

      // Every conversation about one of them, in full
      return heldConversations(memory, proposals).map((held) =>
        conversationInFullOf(held, proposals.find((proposal) => proposal.id === held.proposalId)!)
      )
    },
    () => null
  )

  // The selection's discussions, their counts, and how far the reader has seen them
  await stubSelectionComments(page, memory.discussions, memory.seen, () => stored, answerRead)

  // A function which saves a write as the backend does, answering it with nothing to say or with the refusal
  const answerWrite = async (route: Route, write: (held: HeldSelection) => HeldSelection) => {
    try {
      // What the backend holds once the write is saved
      stored = write(stored)

      // Saved, with nothing to say
      return await route.fulfill({ status: 204 })
    } catch (error) {
      // Anything but a refusal is the fake's own failure
      if (!(error instanceof SelectionWriteRefused)) throw error

      // Refused, with the status and the code the backend refuses it with
      return await refuse(route, SELECTION_WRITE_REFUSALS[error.code], error.code)
    }
  }

  // A write to one slot: a placement, an emptying, or a trade with a neighbour
  await page.route(isSlotWrite, async (route) => {
    // The call as it went out
    const request = route.request()

    // The slot it names, and whether it is a trade
    const [, boardId = '', paperId = '', index = '', move] =
      SLOT_WRITE_PATH.exec(new URL(request.url()).pathname) ?? []

    // The slot, addressed as the backend reads it
    const slot = { boardId, paperId, index: Number(index) }

    // Saved or refused, against the categories the reader leads at the time of the write
    return answerWrite(route, (held) =>
      slotWrite(
        held,
        memory.leadCategories,
        request.method(),
        move !== undefined,
        slot,
        request.postData()
      )
    )
  })

  // A write to one proposal
  await page.route(isProposalWrite, async (route) => {
    // The call as it went out
    const request = route.request()

    // The proposal it names, and which change
    const [, proposalId = '', change] =
      PROPOSAL_WRITE_PATH.exec(new URL(request.url()).pathname) ?? []

    // Saved or refused, against the categories the reader leads and the scales rated on at the time of the write
    return answerWrite(route, (held) =>
      proposalWrite(
        held,
        memory.leadCategories,
        scalesAt(reply),
        request.method(),
        change,
        proposalId,
        request.postData()
      )
    )
  })

  // A board finalized into the rounds of the cycle it picks for
  await page.route(isFinalization, async (route) => {
    // The call as it went out
    const request = route.request()

    // The board it names
    const [, boardId = ''] = FINALIZATION_PATH.exec(new URL(request.url()).pathname) ?? []

    // Saved or refused
    return answerWrite(route, (held) => finalizationWrite(held, request.method(), boardId))
  })

  // The way to change the reply
  return (nextReply) => {
    // Every read from here on answered this way
    reply = nextReply

    // Out of what the reply has the backend hold
    stored = selectionHeldAt(nextReply)
  }
}

/**
 * A problem's card in the pool.
 *
 * @param page - The page.
 * @param proposal - The problem.
 *
 * @returns The card.
 */
export function cardOf(page: Page, proposal: Proposal) {
  // The pool's only card naming the problem
  return page.getByRole('article').filter({ hasText: proposal.title })
}

/**
 * The button opening a problem's menu of rarer actions.
 *
 * @param scope - Where the button is, a card or a problem's own page.
 * @param proposal - The problem.
 *
 * @returns The button.
 */
export function actionsButton(scope: Locator | Page, proposal: Proposal): Locator {
  // The only button naming the problem's actions
  return scope.getByRole('button', {
    name: selectionText('actions.moreFor', { number: proposal.number }),
  })
}

/**
 * Switches the elementary category on for a problem through its menu, waits for the read the write sets off, and
 * closes the menu again.
 *
 * @param page - The page.
 * @param scope - Where the problem's menu stands: its card in the pool, or the problem's own page.
 * @param proposal - The problem.
 */
export async function switchElementaryOn(
  page: Page,
  scope: Locator | Page,
  proposal: Proposal
): Promise<void> {
  // The button opening the problem's menu
  const menuButton = actionsButton(scope, proposal)

  // The menu, opened
  await menuButton.click()

  // The answer to the read after the write
  const readAfterWrite = page.waitForResponse(SELECTION_ENDPOINT)

  // The elementary category, switched on
  await page
    .getByRole('menuitemcheckbox', { name: messages.competitionCategories.elementary })
    .click()

  // Once the read has landed
  await readAfterWrite

  // And the menu closed again
  await closeMenuFromKeyboard(menuButton)
}

/**
 * The row on a problem's card opening one tab of the problem's page, named after the tab and how much it holds.
 *
 * @param card - The card.
 * @param tab - The tab.
 * @param count - How much the tab holds, which the row shows once it is above zero.
 * @param hasNews - Whether some of what the tab holds is new to the reader, which the row says after its count.
 *
 * @returns The row.
 */
export function tabRowOn(card: Locator, tab: ProposalTab, count: number, hasNews = false) {
  // The tab's name
  const label = selectionCopy.detail[`${tab}Tab`]

  // The tab's name with the count where there is one
  const counted = count === 0 ? label : `${label} ${count}`

  // The card's only link named so, saying what is new where something is
  return card.getByRole('link', {
    name: hasNews ? `${counted} ${messages.ui.content.includingNew}` : counted,
    exact: true,
  })
}

/**
 * A problem's heading on its own page. The pool laid out as its discussions heads the problem's thread with the same
 * words, so the page's heading is told apart by its {@link DETAIL_HEADING_ATTRIBUTE}.
 *
 * @param page - The page.
 * @param proposal - The problem.
 *
 * @returns The heading.
 */
export function headingOf(page: Page, proposal: Proposal) {
  // The second-level heading naming the problem that heads the problem's own page
  return page
    .getByRole('heading', { level: 2, name: proposal.title })
    .and(page.locator(DETAIL_HEADING_ATTRIBUTE.selectorFor(proposal.id)))
}

/**
 * The pool's search box.
 *
 * @param page - The page.
 *
 * @returns The box.
 */
export function searchBox(page: Page): Locator {
  // The only search box named so
  return page.getByRole('searchbox', { name: selectionCopy.pool.search })
}

/**
 * The board panel beside the pool.
 *
 * @param page - The page.
 *
 * @returns The panel.
 */
export function boardPanel(page: Page): Locator {
  // The page's only region named as the board
  return page.getByRole('region', { name: selectionCopy.board.label })
}

/**
 * The pool's line counting the problems that made it through.
 *
 * @param page - The page.
 * @param count - How many problems the line counts.
 *
 * @returns The line.
 */
export function problemCount(page: Page, count: number): Locator {
  // The line counting that many problems, declined for the number
  return page.getByText(pluralText('problems', { count }), { exact: true })
}

/**
 * One slot on the board on screen.
 *
 * @param page - The page.
 * @param label - The slot's short label, like E1.
 *
 * @returns The slot's row.
 */
export function slotOf(page: Page, label: string): Locator {
  // The board's only row carrying the label
  return boardPanel(page)
    .getByRole('listitem')
    .filter({ has: page.getByText(label, { exact: true }) })
}

/**
 * The mark on a problem's filing line naming one slot it fills.
 *
 * @param scope - Where the filing line is, a card or a problem's own page.
 * @param board - The board holding the slot.
 * @param label - The slot's short label, like E1.
 *
 * @returns The mark.
 */
export function placementOf(scope: Locator, board: Board, label: string): Locator {
  // The mark naming the board, narrowed to the one naming the slot as well
  return scope
    .locator('span')
    .filter({ has: scope.page().getByText(board.name, { exact: true }) })
    .filter({ has: scope.page().getByText(label, { exact: true }) })
}

/**
 * Opens the pool and waits until every card is drawn.
 *
 * @param page - The page.
 */
export async function openPool(page: Page): Promise<void> {
  // The pool
  await page.goto(SELECTION_PATH)

  // Once every card is drawn
  await expect(page.getByRole('article')).toHaveCount(ON_OFFER_COUNT, {
    timeout: SETTLE_TIMEOUT_MS,
  })
}

/**
 * The switch to another board: the button naming the board on screen, which opens the menu of boards.
 *
 * @param page - The page.
 * @param board - The board on screen.
 *
 * @returns The switch.
 */
export function boardMenu(page: Page, board: Board): Locator {
  // The board panel's button naming the board
  return boardPanel(page).getByRole('button', { name: board.name })
}

/**
 * Puts another board on screen through the menu of boards.
 *
 * @param page - The page.
 * @param from - The board on screen.
 * @param to - The board to put on screen.
 */
export async function pickBoard(page: Page, from: Board, to: Board): Promise<void> {
  // The menu of boards, opened from the board on screen
  await boardMenu(page, from).click()

  // The other board, picked
  await page.getByRole('menuitemcheckbox', { name: to.name }).click()

  // On screen
  await expect(boardMenu(page, to)).toBeVisible()
}

/**
 * The day a cycle's rounds open, as the page writes it in the site's time zone.
 *
 * @param cycle - The cycle.
 *
 * @returns The day and the month.
 */
export function cycleDate(cycle: BoardCycle): string {
  // The day, in the site's time zone
  return new Intl.DateTimeFormat('en', {
    day: 'numeric',
    month: 'long',
    timeZone: 'Europe/Bratislava',
  }).format(new Date(cycle.opensAt))
}

/**
 * The line naming the rounds a board picks for or went into, and the day they open or opened.
 *
 * @param page - The page.
 * @param board - The board, picking for a cycle.
 *
 * @returns The line.
 */
export function statusLine(page: Page, board: BoardPickingForCycle): Locator {
  // The day its rounds open
  const date = cycleDate(board.cycle)

  // The line's copy, by where the board stands against its cycle
  const key = statusKeyOf(board.cycle.stage)

  // The line naming the rounds and the day
  return boardPanel(page).getByText(selectionText(key, { cycle: board.cycle.name, date }))
}

/**
 * The copy of the line naming a board's rounds: the ones a draft picks for, or the ones a finalized board went
 * into, in the past once they have opened.
 *
 * @param stage - Where the board stands against its cycle.
 *
 * @returns The copy's key.
 */
function statusKeyOf(
  stage: BoardStage
): 'board.statusDraft' | 'board.statusFinalized' | 'board.statusOpened' {
  // The copy by where the board stands
  switch (stage) {
    case 'finalizable':
    case 'unfinalizable':
      return 'board.statusDraft'
    case 'finalized':
      return 'board.statusFinalized'
    case 'opened':
      return 'board.statusOpened'

    // Every stage is handled above
    default:
      return assertNever(stage)
  }
}

/**
 * Lets time run on until the page reads the selection again on its own. The page holds that read back while one of
 * its own writes is out, such as marking an opened conversation read, and starts the wait over once the write lands.
 * So the clock keeps jumping until a read goes out.
 *
 * @param page - The page.
 */
export async function untilSelectionReadAgain(page: Page): Promise<void> {
  // Jumped forward until a read goes out
  await expect(async () => {
    // The next read's answer
    const answered = page.waitForResponse(SELECTION_ENDPOINT, { timeout: LANDING_WINDOW_MS })

    // Long enough for the selection to be read again
    await page.clock.fastForward('00:31')

    // Once it has landed
    await answered
  }).toPass({ timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Holds every read of the selection from now on until the test lets them through, so what the page shows meanwhile
 * is its own doing rather than a read's.
 *
 * @param page - The page.
 *
 * @returns A function which lets the held reads, and every later one, through.
 */
export async function holdReads(page: Page): Promise<() => void> {
  // The gate every read waits at
  const gate = await gateReads(page, SELECTION_ENDPOINT)

  // Shut from here on, handing back the way to open it
  return gate.hold()
}
