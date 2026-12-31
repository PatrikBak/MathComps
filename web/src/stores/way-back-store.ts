import { create } from 'zustand'

/**
 * Where the site is sending the reader back to, and the ways to change that.
 */
type WayBackState = {
  /** The query of the address the site is sending the reader back to, null while it is sending them nowhere. */
  query: string | null
  /** Notes where the site is sending the reader back to, given the whole address, query and fragment included. */
  begin: (address: string) => void
  /** Forgets where the site was sending the reader back to, for when they are there. */
  end: () => void
}

/**
 * The store of where the site is sending the reader back to. Signing in takes the reader off a page and brings them
 * back to it, and that page has to tell their return from a link. It is never on screen together with the sign-in
 * page, so the address is kept outside both.
 */
export const useWayBackStore = create<WayBackState>((set) => ({
  query: null,

  begin: (address) =>
    // The query alone, since a path that names no language is redirected on the way
    set({ query: new URL(address, window.location.origin).searchParams.toString() }),

  end: () => set({ query: null }),
}))
