import { create } from 'zustand'

/**
 * The query the problem archive was last on screen with, and the way to note another one.
 */
type ArchiveQueryState = {
  /** The query, without its `?`; empty for an archive with a bare address, or one not opened yet. */
  query: string
  /** Notes the query the archive is on screen with. */
  note: (query: string) => void
}

/**
 * The store of the query the problem archive was last on screen with. Next keeps the archive's page once for each
 * language it was read in, each with the state the reader left it in, so what they last had is kept outside them all.
 */
export const useArchiveQueryStore = create<ArchiveQueryState>((set) => ({
  query: '',

  note: (query) => set({ query }),
}))
