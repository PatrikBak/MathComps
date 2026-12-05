import { useSearchParams } from 'next/navigation'

import { type InPlaceLink, inPlaceLink } from '@/components/shared/utils/in-place-link'

import { useSelectionWorkspace } from '../components/SelectionWorkspaceProvider'
import { detailHref, type DetailPage } from '../model/selection-routes'
import { useSelectionOrganization } from './selection-organization'

/**
 * A function which gives the props of a link opening a page in full over the pool.
 */
export type DetailLinkTo = (page: DetailPage) => InPlaceLink

/**
 * A hook giving the links that open a page in full over the pool without leaving the page. Clicked or followed in a
 * new tab, such a link keeps every parameter of the address that the page it opens doesn't write itself, as
 * {@link detailHref} does.
 *
 * @returns A function which gives the props of the link opening a page.
 */
export function useDetailLink(): DetailLinkTo {
  // A function which opens a page in full over the pool
  const { openDetail } = useSelectionWorkspace()

  // The address's query parameters
  const searchParams = useSearchParams()

  // The organization whose selection holds the page's subject
  const organization = useSelectionOrganization()

  // A function which gives the link to a page, opening it over the pool on a plain click
  const detailLinkTo: DetailLinkTo = (page) =>
    inPlaceLink(detailHref(organization, page, searchParams), (link) => openDetail(page, link))

  // The function giving each page's link
  return detailLinkTo
}
