import { namesTheSameItemsInOrder, parseMember } from '@/components/shared/utils/collection-utils'
import { getRequiredEnv } from '@/components/shared/utils/env-utils'

/**
 * Retrieves the public site URL from environment variables.
 *
 * @returns The site URL with no trailing slash
 */
function getSiteUrl(): string {
  return getRequiredEnv('NEXT_PUBLIC_SITE_URL')
}

/**
 * Retrieves the public Cloudflare R2 URL from environment variables.
 *
 * @returns The R2 public URL with no trailing slash
 */
export function getR2BaseUrl(): string {
  return getRequiredEnv('NEXT_PUBLIC_R2_URL')
}

/**
 * Builds API URL for the given endpoint path.
 *
 * Development: Uses /api prefix which Next.js strips via rewrites
 * Production: Uses direct backend URL without /api prefix
 *
 * @param path - The endpoint path
 * @param query - Optional query parameters, encoded and appended as a `?` string
 * @returns The full API URL for the endpoint
 */
export function buildApiUrl(path: string, query?: Record<string, string>): string {
  // The backend API base URL
  const baseUrl = getRequiredEnv('NEXT_PUBLIC_API_URL')

  // The encoded query string, or nothing when no params were given
  const suffix = query ? `?${new URLSearchParams(query)}` : ''

  // The path with its query string attached
  const fullPath = `${path}${suffix}`

  // Production: hit the backend URL directly
  // Development: fall back to the /api prefix Next.js rewrites away
  return baseUrl ? `${baseUrl}${fullPath}` : `/api${fullPath}`
}

/**
 * Generates a canonical URL for a given path.
 *
 * Canonical URLs tell search engines which URL is the authoritative "master"
 * version of a page. This prevents duplicate content issues when the same
 * content is accessible via multiple URLs (e.g., with/without trailing slash,
 * with query params, or via different domains).
 *
 * @param path - The URL path (should include locale prefix if applicable)
 *
 * @returns The full canonical URL (e.g., 'https://example.com/sk/about')
 */
export function getCanonicalUrl(path: string = ''): string {
  const cleanPath = path.startsWith('/') ? path : `/${path}`
  return `${getSiteUrl()}${cleanPath}`
}

/**
 * Reduces an address to a path on this site, with its query and fragment. {@link getCanonicalUrl} goes the other way.
 *
 * @param address - The address, with an origin or without one.
 *
 * @returns The path, or null when the address leads off the site or can't be read.
 */
export function toSitePath(address: string): string | null {
  // The site's own address, which an address without an origin belongs to
  const site = new URL(getSiteUrl())

  // The address as a browser reads it, null when it can't be read
  const url = URL.parse(address, site)

  // An address that leads to another site, or can't be read
  if (url?.origin !== site.origin) return null

  // The address without its origin
  const path = `${url.pathname}${url.search}${url.hash}`

  // Only a path opening with a single slash stays on the site, since two slashes name another site
  return /^\/(?!\/)/.test(path) ? path : null
}

/**
 * Reduces a URL to its bare display domain — the hostname without the `www.` prefix, scheme, or path.
 *
 * @param href - The absolute URL to reduce.
 *
 * @returns The bare domain (e.g. `skmo.sk` from `https://www.skmo.sk/about`).
 */
export function getDisplayDomain(href: string): string {
  // Parse out the hostname, then drop a leading www.
  return new URL(href).hostname.replace(/^www\./, '')
}

/**
 * Checks if the given URL is an external link (i.e. a link to a different domain)
 *
 * @param href - The URL to check
 *
 * @returns True if the URL is external, false otherwise
 */
export function isExternalHref(href: string): boolean {
  // scheme:// or //host, or common non-http schemes
  return /^(?:[a-z][a-z0-9+.-]*:)?\/\//i.test(href) || /^(mailto|tel|sms|geo):/i.test(href)
}

/**
 * Normalizes an App Router page's awaited `searchParams` (a plain record whose values may be a
 * string, a repeated-key array, or absent) into a {@link URLSearchParams}, so server code can read
 * the query with the same API the client uses.
 *
 * @param params - The awaited `searchParams` record from a page.
 *
 * @returns The query as {@link URLSearchParams} (repeated keys preserved, absent keys dropped).
 */
export function toUrlSearchParams(
  params: Record<string, string | string[] | undefined>
): URLSearchParams {
  // Flatten each key into one [key, value] pair per value, dropping absent keys
  const pairs = Object.entries(params).flatMap(([key, value]) => {
    // A repeated query key arrives as an array: keep every value
    if (Array.isArray(value)) return value.map((entry): [string, string] => [key, entry])
    // A single value is one pair; an absent key contributes nothing
    return value === undefined ? [] : [[key, value] as [string, string]]
  })
  // Assemble the query from the flattened pairs
  return new URLSearchParams(pairs)
}

/**
 * Puts a query string on the address the reader is on, leaving the page exactly where it stands.
 *
 * Written straight to history rather than routed, because the page has already answered for the values
 * being written and a route would refetch it to change nothing the reader can see.
 *
 * @param query - The query string, without its `?`; an empty one leaves the address bare.
 */
export function replaceQuery(query: string): void {
  // The query on the address, leaving the page where it stands
  window.history.replaceState(null, '', addressWithQuery(query))
}

/**
 * Puts a query string on the address the reader is on as a new step in history, so the back button returns to
 * the address as it stood. Written straight to history for the same reason as {@link replaceQuery}.
 *
 * @param query - The query string, without its `?`; an empty one leaves the address bare.
 */
export function pushQuery(query: string): void {
  // The query on the address, as a new step in history
  window.history.pushState(null, '', addressWithQuery(query))
}

/**
 * An address's query with one writer's parameters set to what it says now, for an address several writers share.
 * Every parameter the writer doesn't own stays as it stands. An address already carrying the writer's parameters as
 * it says them comes back unchanged, its order included.
 *
 * @param address - The address's query parameters, left as they are.
 * @param query - What the writer says now, as a query string without its `?`.
 * @param ownedParams - Every parameter the writer owns; one the query leaves out is left out of the result.
 *
 * @returns The query to put on the address.
 */
export function mergeOwnedParamsInto(
  address: URLSearchParams,
  query: string,
  ownedParams: readonly string[]
): URLSearchParams {
  // The query as it stands, in a copy of its own
  const merged = new URLSearchParams(address)

  // What the writer says now
  const said = new URLSearchParams(query)

  // The writer's parameters as the address carries them, in the address's order
  const carried = new URLSearchParams([...merged].filter(([param]) => ownedParams.includes(param)))

  // An address already saying what the writer says stays exactly as it stands
  if (carried.toString() === said.toString()) return merged

  // Without the writer's own parameters
  ownedParams.forEach((param) => merged.delete(param))

  // The writer's parameters, as it says them now
  said.forEach((value, param) => merged.append(param, value))

  // The query to put on the address
  return merged
}

/**
 * The query of the address the reader is on with one writer's parameters set to what it says now, as
 * {@link mergeOwnedParamsInto} merges them.
 *
 * @param query - What the writer says now, as a query string without its `?`.
 * @param ownedParams - Every parameter the writer owns; one the query leaves out is left out of the result.
 *
 * @returns The query to put on the address, without its `?`.
 */
export function mergeOwnedParams(query: string, ownedParams: readonly string[]): string {
  // The address the reader is on, merged
  return mergeOwnedParamsInto(
    new URLSearchParams(window.location.search),
    query,
    ownedParams
  ).toString()
}

/**
 * A query as a plain record, each parameter holding every value it takes in order, so a parameter the query
 * repeats survives as a list. {@link toUrlSearchParams} goes the other way.
 *
 * @param params - The query.
 *
 * @returns The values of each parameter, by its name.
 */
export function toQueryRecord(params: URLSearchParams): Record<string, string[]> {
  // Every parameter once, in the order it first appears, with all its values
  return Object.fromEntries(
    [...new Set(params.keys())].map((param) => [param, params.getAll(param)])
  )
}

/**
 * Whether the address carries every parameter a query names, each with the values the query gives it, in its order.
 * Parameters the query leaves out don't count, and neither does the order between different parameters.
 *
 * @param query - What a writer says, as a query string without its `?`.
 *
 * @returns True when the address already says it.
 */
export function addressCarries(query: string): boolean {
  // The address's query as it stands
  const carried = new URLSearchParams(window.location.search)

  // What the writer says
  const said = new URLSearchParams(query)

  // Every parameter said, holding the same values on the address
  return [...new Set(said.keys())].every((param) =>
    namesTheSameItemsInOrder(carried.getAll(param), said.getAll(param))
  )
}

/**
 * A setting the URL carries in one query parameter. A URL without the parameter means the first option.
 *
 * @template TOption - One of the options.
 */
export type AddressedChoice<TOption extends string> = {
  /** The query parameter's name. */
  param: string
  /** The values the setting can take, the first being the default. */
  options: readonly [TOption, ...TOption[]]
}

/**
 * The option a URL picks.
 *
 * @template TOption - One of the options.
 *
 * @param searchParams - The URL's query parameters.
 * @param choice - The setting.
 *
 * @returns The option the URL names, or the first one when it names none of them.
 */
export function addressedOptionOf<TOption extends string>(
  searchParams: Pick<URLSearchParams, 'get'>,
  choice: AddressedChoice<TOption>
): TOption {
  // The option the URL names, or the first one when it names none of them
  return parseMember(searchParams.get(choice.param), choice.options) ?? choice.options[0]
}

/**
 * The query string for an option.
 *
 * @template TOption - One of the options.
 *
 * @param choice - The setting.
 * @param option - The option picked.
 *
 * @returns The query string, without its `?`; empty for the first option, which a URL without the parameter means.
 */
export function addressedOptionQuery<TOption extends string>(
  choice: AddressedChoice<TOption>,
  option: TOption
): string {
  // The first option, which a URL without the parameter already means
  if (option === choice.options[0]) return ''

  // Any other option, named in the URL
  return new URLSearchParams({ [choice.param]: option }).toString()
}

/**
 * A value the address names in query parameters of its own: which parameters those are, and how the value goes onto
 * the address and comes back off it.
 *
 * @template TValue - The value.
 */
export type AddressedValue<TValue> = {
  /** Every query parameter the value owns on the address. */
  params: readonly string[]
  /** The value an address names. */
  read: (searchParams: URLSearchParams) => TValue
  /**
   * The query string naming a value, without its `?`. A value read off an address comes back as the parameters that
   * address had.
   */
  toQuery: (value: TValue) => string
}

/**
 * How a value one query parameter names goes onto the address and comes back off it. The address leaves the
 * parameter out while there is no value.
 *
 * @param param - The query parameter.
 *
 * @returns The value's place on the address.
 */
export function paramAddress(param: string): AddressedValue<string | null> {
  // The parameter alone, holding the value, or left out while there is none
  return {
    params: [param],
    read: (searchParams) => searchParams.get(param),
    toQuery: (value) => (value === null ? '' : new URLSearchParams({ [param]: value }).toString()),
  }
}

/**
 * The path the reader is on with a query string on it, in place of whatever query and fragment the address had.
 *
 * @param query - The query string, without its `?`; an empty one leaves the address bare.
 *
 * @returns The address.
 */
function addressWithQuery(query: string): string {
  // The path the reader is on
  const { pathname } = window.location

  // With the query on it, or bare
  return query ? `${pathname}?${query}` : pathname
}
