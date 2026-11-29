import { describe, expect, it } from 'vitest'

import {
  detailHref,
  detailOf,
  detailQuery,
  PAPER_TABS,
  PROPOSAL_TABS,
  tabOf,
} from '../selection-routes'

describe('detailOf', () => {
  it('opens a problem, and a paper the address names beside it waits', () => {
    // An address naming both
    const params = new URLSearchParams('problem=p4&paper=e1')

    // The page it opens
    const detail = detailOf(params)

    // The problem's
    expect(detail).toEqual({ kind: 'proposal', id: 'p4' })
  })

  it('reads back the paper page an address was written for', () => {
    // A paper's page on its comments, written out as an address
    const query = detailQuery({ kind: 'paper', id: 'e1', tab: 'comments' })

    // The page the address opens
    const detail = detailOf(new URLSearchParams(query))

    // The same paper
    expect(detail).toEqual({ kind: 'paper', id: 'e1' })
  })
})

describe('tabOf', () => {
  it('opens the first tab for a tab only another page has', () => {
    // A paper's address naming a problem page's tab
    const params = new URLSearchParams('paper=e1&tab=conversations')

    // The tab the paper opens on
    const paperTab = tabOf(params, PAPER_TABS)

    // The tab a problem would open on
    const proposalTab = tabOf(params, PROPOSAL_TABS)

    // The paper's first tab, while a problem keeps the one named
    expect(paperTab).toBe('problems')
    expect(proposalTab).toBe('conversations')
  })
})

describe('detailHref', () => {
  it('opens a problem over the paper the address names, and a paper alone, each under the pool as it stands', () => {
    // An address naming the board b2, the pool narrowed to two categories and laid out by ratings, and the paper e1
    const address = new URLSearchParams(
      'board=b2&category=intermediate&category=advanced&view=ratings&paper=e1'
    )

    // A problem's link, on that address
    const problemHref = detailHref(
      'mathcomps',
      { kind: 'proposal', id: 'p4', tab: 'comments' },
      address
    )

    // Another paper's link, on the same address
    const paperHref = detailHref('mathcomps', { kind: 'paper', id: 'i1', tab: undefined }, address)

    // The pool as it stands, both categories kept
    const pool = { board: ['b2'], category: ['intermediate', 'advanced'], view: ['ratings'] }

    // The problem over e1, and the other paper with nothing beneath it, both over that pool
    expect(problemHref.query).toEqual({
      ...pool,
      paper: ['e1'],
      problem: ['p4'],
      tab: ['comments'],
    })
    expect(paperHref.query).toEqual({ ...pool, paper: ['i1'] })
  })
})
