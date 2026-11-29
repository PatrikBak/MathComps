import type { RouteHref } from '@/components/shared/components/AppLink'
import { parseMember } from '@/components/shared/utils/collection-utils'
import type { AddressedChoice } from '@/components/shared/utils/url-utils'
import { ROUTES } from '@/i18n/i18n'

/** The query parameter naming the problem open in full. */
export const OPEN_PROPOSAL_PARAM = 'problem'

/** The query parameter naming the paper open in full, or the one a problem open in full was opened over. */
export const OPEN_PAPER_PARAM = 'paper'

/** The query parameter naming the tab a page opens on. */
export const DETAIL_TAB_PARAM = 'tab'

/** The query parameter naming the conversation open over a problem's page. */
export const OPEN_CONVERSATION_PARAM = 'conversation'

/** Every query parameter the conversation open over a problem's page owns. */
export const CONVERSATION_PARAMS = [OPEN_CONVERSATION_PARAM] as const

/** The query parameter naming the board on screen beside the pool. */
export const BOARD_PARAM = 'board'

/** The query parameter naming how the pool is laid out. */
export const POOL_VIEW_PARAM = 'view'

/** The ways the pool can be laid out, the first being the one it shows by default. */
export const POOL_VIEWS = ['problems', 'ratings', 'comments'] as const

/** One way the pool can be laid out. */
export type PoolViewMode = (typeof POOL_VIEWS)[number]

/** How the pool is laid out, as the URL carries it. */
export const POOL_VIEW: AddressedChoice<PoolViewMode> = {
  param: POOL_VIEW_PARAM,
  options: POOL_VIEWS,
}

/** The query parameter holding the comments order. */
export const COMMENTS_ORDER_PARAM = 'order'

/**
 * The orders the pool's comments can come in, the first being the default: newest activity first, or by problem, the
 * drafts' first, then the pool's, then the finalized boards'.
 */
export const COMMENTS_ORDERS = ['newest', 'problem'] as const

/** One order the pool's comments can come in. */
export type CommentsOrder = (typeof COMMENTS_ORDERS)[number]

/** The comments order, as the URL carries it. */
export const COMMENTS_ORDER: AddressedChoice<CommentsOrder> = {
  param: COMMENTS_ORDER_PARAM,
  options: COMMENTS_ORDERS,
}

/** Every query parameter the page open over the pool owns. */
export const DETAIL_PARAMS = [
  OPEN_PROPOSAL_PARAM,
  OPEN_PAPER_PARAM,
  DETAIL_TAB_PARAM,
  OPEN_CONVERSATION_PARAM,
] as const

/** The tabs of a problem's page, the first being the one a problem opens on by default. */
export const PROPOSAL_TABS = ['comments', 'conversations'] as const

/** One tab of a problem's page. */
export type ProposalTab = (typeof PROPOSAL_TABS)[number]

/**
 * The tabs of a paper's page, the first being the one a paper opens on by default. Tabs the pool also offers as views
 * keep their order in {@link POOL_VIEWS}.
 */
export const PAPER_TABS = ['problems', 'ratings', 'comments'] as const

/** One tab of a paper's page. */
export type PaperTab = (typeof PAPER_TABS)[number]

/**
 * One page of a kind open over the pool, whichever of its tabs shows.
 */
type OpenPage<TKind extends string> = {
  /** What the page shows. */
  kind: TKind
  /** The page's subject. */
  id: string
}

/**
 * One page of a kind, as an address opens it.
 */
type PageOn<TKind extends string, TTab extends string> = OpenPage<TKind> & {
  /** The tab it opens on; the first when undefined. */
  tab: TTab | undefined
}

/** A page the pool makes way for, as an address opens it. */
export type DetailPage = PageOn<'proposal', ProposalTab> | PageOn<'paper', PaperTab>

/** The page open over the pool, whichever of its tabs shows. */
export type OpenDetail = OpenPage<'proposal'> | OpenPage<'paper'>

/** The query parameter naming each kind of page's subject. */
const SUBJECT_PARAMS: Record<DetailPage['kind'], string> = {
  proposal: OPEN_PROPOSAL_PARAM,
  paper: OPEN_PAPER_PARAM,
}

/**
 * Every query parameter each kind of page writes itself. A problem's leaves the paper it was opened over as it
 * stands, so a problem opened while the address names a paper opens over that paper. A paper's owns them all.
 * Each kind also owns the conversation open over a problem, so a page opens with none.
 */
export const PAGE_PARAMS: Record<DetailPage['kind'], readonly string[]> = {
  proposal: [OPEN_PROPOSAL_PARAM, DETAIL_TAB_PARAM, OPEN_CONVERSATION_PARAM],
  paper: DETAIL_PARAMS,
}

/**
 * The query parameters that open one page in full, naming the tab only where one is asked for.
 *
 * @param page - The page and the tab it opens on.
 *
 * @returns The parameters, by name.
 */
function detailSearch({ kind, id, tab }: DetailPage): Record<string, string> {
  // The page's subject, and the tab where one is asked for
  return {
    [SUBJECT_PARAMS[kind]]: id,
    ...(tab === undefined ? {} : { [DETAIL_TAB_PARAM]: tab }),
  }
}

/**
 * The query string that opens one page in full.
 *
 * @param page - The page and the tab it opens on.
 *
 * @returns The query string, without its `?`.
 */
export function detailQuery(page: DetailPage): string {
  // The parameters, written out as a query string
  return new URLSearchParams(detailSearch(page)).toString()
}

/**
 * The paper the problem an address opens was opened over.
 *
 * @param searchParams - The address's query parameters.
 *
 * @returns The paper's id, or null when the address opens no problem or the problem was opened over none.
 */
export function paperBeneathOf(searchParams: URLSearchParams): string | null {
  // An address opening no problem has nothing open over a paper
  if (searchParams.get(OPEN_PROPOSAL_PARAM) === null) return null

  // The paper named beside the problem, if any
  return searchParams.get(OPEN_PAPER_PARAM)
}

/**
 * The localized-route href of an organization's selection.
 */
type SelectionHref = {
  /** The route, dynamic segment and all. */
  pathname: typeof ROUTES.ORGANIZATION_SELECTION
  /** What fills the route's dynamic segment. */
  params: {
    /** The organization's slug. */
    slug: string
  }
}

/**
 * Where an organization's selection lives, named by its route so each language gets its own path.
 *
 * @param organization - The organization's slug.
 *
 * @returns The route of the organization's pool.
 */
export function selectionHref(organization: string): SelectionHref {
  // The pool's route, naming the organization
  return { pathname: ROUTES.ORGANIZATION_SELECTION, params: { slug: organization } }
}

/**
 * The board an address names, as the query parameters keeping it on screen.
 *
 * @param address - The query parameters of the current address; null for a link from outside the pool.
 *
 * @returns The parameter naming the board, or none where the address names no board.
 */
function boardSearch(address: Pick<URLSearchParams, 'get'> | null): Record<string, string> {
  // The board the address names
  const boardId = address?.get(BOARD_PARAM) ?? null

  // The board, or nothing to keep on screen
  return boardId === null ? {} : { [BOARD_PARAM]: boardId }
}

/**
 * Where the pool lives with the board the current address names on screen, named by its route so each language gets
 * its own path.
 *
 * @param organization - The slug of the organization whose pool it is.
 * @param address - The query parameters of the current address.
 *
 * @returns The pool's route, carrying the board.
 */
export function poolHref(organization: string, address: Pick<URLSearchParams, 'get'>): RouteHref {
  // The pool's route, carrying the board
  return { ...selectionHref(organization), query: boardSearch(address) }
}

/**
 * Where one page lives, named by its route so each language gets its own path. The board the current address names
 * stays on screen beside every page. The paper it names stays beside a page that leaves it standing, as
 * {@link PAGE_PARAMS} has it, so the page opens over it.
 *
 * @param organization - The slug of the organization whose selection holds the page's subject.
 * @param page - The page and the tab it opens on.
 * @param address - The query parameters of the current address; null for a link from outside the pool.
 *
 * @returns The pool's route with the page open over it.
 */
export function detailHref(
  organization: string,
  page: DetailPage,
  address: Pick<URLSearchParams, 'get'> | null
): RouteHref {
  // The board, kept on screen beside every page
  const board = boardSearch(address)

  // The paper the address names
  const paperId = address?.get(OPEN_PAPER_PARAM) ?? null

  // The paper, wherever the page leaves it standing
  const paper =
    paperId === null || PAGE_PARAMS[page.kind].includes(OPEN_PAPER_PARAM)
      ? {}
      : { [OPEN_PAPER_PARAM]: paperId }

  // The pool's route, carrying the board, the page's subject, the tab where one is asked for, and the paper beneath
  return { ...selectionHref(organization), query: { ...board, ...detailSearch(page), ...paper } }
}

/**
 * The page an address opens over the pool, a problem winning over a paper named beside it.
 *
 * @param searchParams - The address's query parameters.
 *
 * @returns The page, or null when the address names none.
 */
export function detailOf(searchParams: URLSearchParams): OpenDetail | null {
  // The problem the address names
  const proposalId = searchParams.get(OPEN_PROPOSAL_PARAM)

  // A problem's page
  if (proposalId !== null) return { kind: 'proposal', id: proposalId }

  // The paper the address names
  const paperId = searchParams.get(OPEN_PAPER_PARAM)

  // A paper's page, or the pool alone when the address names no paper either
  return paperId === null ? null : { kind: 'paper', id: paperId }
}

/**
 * The tab an address opens a page on.
 *
 * @param searchParams - The address's query parameters.
 * @param tabs - The page's tabs, the first being the one it opens on by default.
 *
 * @returns The tab the address names, or the first tab when it names none the page has.
 */
export function tabOf<TTab extends string>(
  searchParams: URLSearchParams,
  tabs: readonly [TTab, ...TTab[]]
): TTab {
  // The tab the address names, or the first one when it names none the page has
  return parseMember(searchParams.get(DETAIL_TAB_PARAM), tabs) ?? tabs[0]
}
