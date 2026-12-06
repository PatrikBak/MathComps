import type { HandoutEnvironmentTarget } from '@/components/features/handouts/handout-metadata-types'
import type { ProblemSource } from '@/components/features/problems/types/problem-api-types'

import type { DefenseTarget } from './defense-target'

/**
 * Who authored a turn in a defense conversation: the AI examiner probing the solution, or the student
 * defending it.
 */
export type TurnRole = 'examiner' | 'candidate'

/**
 * A drawing cut out of a photo a message was sent with.
 */
type DefenseTurnCrop = {
  /** The drawing's identifier. */
  id: string
  /** Where the drawing loads from. */
  link: string
}

/**
 * A photo of a handwritten page a message was sent with.
 */
export type DefenseTurnPhoto = {
  /** The photo's identifier. */
  id: string
  /** Where the page loads from. */
  link: string
  /** The drawings cut out of the page, in the order its reading lists them. */
  crops: readonly DefenseTurnCrop[]
}

/**
 * A single message in a defense conversation: who authored it, its body, and the photos it was sent with.
 */
export type Turn = {
  /** Stable identifier; null while the message is a draft the backend hasn't taken yet. */
  id: string | null
  /** When the message was authored, as an ISO-8601 string; null while it is a draft. */
  createdAt: string | null
  /** Who authored the message. */
  role: TurnRole
  /** The message body as markdown/math source. */
  content: string
  /** The photos of handwritten pages whose text the message carries, in page order; none on the examiner's. */
  photos: readonly DefenseTurnPhoto[]
}

/**
 * A {@link Turn} the backend has persisted: identified for good, and stamped with its authored time.
 */
export type StoredTurn = Turn & {
  /** Stable identifier. */
  id: string
  /** When the message was authored, as an ISO-8601 string. */
  createdAt: string
}

/**
 * How one examiner reply was judged: praise for it, or one way she went wrong. Each failure names a different
 * thing to go and fix, so a report says which way she went wrong rather than merely that she did. The last one
 * says nothing on its own and so comes with its author's own account.
 */
export type DefenseReportCategory =
  | 'praise'
  | 'misunderstood'
  | 'saidSomethingWrong'
  | 'gaveAway'
  | 'missedTheMistake'
  | 'tone'
  | 'other'

/**
 * One way an examiner reply can go wrong: every report category but praise.
 */
export type DefenseFailureCategory = Exclude<DefenseReportCategory, 'praise'>

/**
 * What the examiner did for the student over a whole conversation. An outcome rather than a rating: a defense
 * that ends unpleasantly can be the one that worked. Every member sits on the one axis of what she did, and the
 * last one closes the axis off so every conversation has a place to land. It says nothing on its own and so
 * comes with the student's own account.
 */
export type DefenseOutcome =
  | 'foundTheMistake'
  | 'confirmedTheSolution'
  | 'notEnoughHelp'
  | 'wasOff'
  | 'somethingElse'

/**
 * What a student said about a whole defense conversation.
 */
export type DefenseFeedback = {
  /** What the examiner did for them. */
  outcome: DefenseOutcome
  /** What they said in their own words; null when they let the outcome stand alone. */
  comment: string | null
}

/**
 * The categories a report on a reply carries: praise standing alone, or every way the reply went wrong.
 */
export type TurnReportCategories = readonly ['praise'] | readonly DefenseFailureCategory[]

/**
 * What a student said about one examiner reply: praise, or the ways it went wrong.
 */
export type DefenseTurnReport = {
  /** The reported reply's id. */
  turnId: string
  /** Praise on its own, or every way the reply went wrong. */
  categories: TurnReportCategories
  /** The student's own account; null when they gave none. */
  comment: string | null
}

/**
 * A student's report on a reply that says it went wrong.
 */
export type DefenseTurnComplaint = Omit<DefenseTurnReport, 'categories'> & {
  /** Every way the reply went wrong. */
  categories: readonly DefenseFailureCategory[]
}

/**
 * Which way a student's report on a reply goes: praise for it, or a complaint naming how it went wrong.
 */
export type TurnReportKind = 'praise' | 'failures'

/**
 * The open conversation as the student judges its replies: which one it is, what they already said about each
 * reply, and the writers that change what its transcript shows.
 */
export type ReportedConversation = {
  /** The open conversation, or null when none is saved yet. */
  currentSessionId: string | null
  /** What the student already said about the conversation's replies, by reply. */
  reports: ReadonlyMap<string, DefenseTurnReport>
  /** Shows what the student now says about a reply, replacing what it showed before. */
  setReport: (sessionId: string, report: DefenseTurnReport) => void
  /** Shows a reply as carrying nothing again. */
  clearReport: (sessionId: string, turnId: string) => void
}

/**
 * The handout environment a defense is held against: the same two ids whether a request names it or a
 * listing reads it back.
 */
export type NamedHandoutTarget = {
  /** The discriminant. */
  kind: 'handout'
} & HandoutEnvironmentTarget

/**
 * A stored defense held against one archive problem, as the API names it.
 */
type ProblemSessionTarget = {
  /** The discriminant. */
  kind: 'problem'
  /** The problem being defended. */
  problemId: string
}

/**
 * What a stored defense says it is about, in the shape the API returns it: a handout's environment, or an
 * archive problem. Flatter than the {@link DefenseTarget} the surface works in, which also carries what a
 * competition area needs to key its own caches by.
 */
export type DefenseSessionTarget = NamedHandoutTarget | ProblemSessionTarget

/**
 * One defense conversation a student has held about a single problem: the full transcript plus its
 * identity. A student may hold several about the same problem over time.
 */
export type DefenseSession = {
  /** Stable identifier. */
  id: string
  /** What this defense is about, as the API says it. */
  target: DefenseSessionTarget
  /** The problem statement as it stood when the session was started. */
  statement: string
  /** Whether it is argued against a statement its target no longer has in any language. */
  hasOlderStatement: boolean
  /** The conversation so far, oldest first. */
  turns: StoredTurn[]
  /** What the student said about the conversation; null until they say anything. */
  feedback: DefenseFeedback | null
  /** What the student holds against the conversation's replies, one entry per reported reply. */
  reports: DefenseTurnReport[]
  /**
   * Whether the student is graded on it: they started it while an entry of theirs that somebody grades was
   * counting. That makes it the record of what they argued under the entry, so nothing may rewind or delete it.
   */
  isGraded: boolean
}

/**
 * The caps a defense is held to: what a student may type, how many photos a message may carry and how large each
 * is read, and how far a conversation may go. They are the backend's own configuration, so they can change
 * without a deploy.
 */
export type DefenseLimits = {
  /** The longest a single student message may be, in characters. */
  maxCandidateChars: number
  /** The longest a feedback comment may be, in characters. */
  maxFeedbackCommentChars: number
  /** The most messages the student may send in one conversation. */
  maxMessagesPerDefense: number
  /** The most photos one message may carry. */
  maxPhotosPerMessage: number
  /** The most pixels a photo keeps along its longer side once read; a larger one is shrunk to it. */
  photoLongEdge: number
}

/**
 * The examiner's canned lines, in the reader's language. Written down on the backend alone, so the greeting
 * an unsaved conversation shows is the one a saved conversation carries.
 */
export type DefenseCopy = {
  /** The greeting that opens every conversation. */
  opener: string
}

/**
 * What a problem's defense surface opens on: the conversations held against it, and the caps a further one
 * is held to.
 */
export type DefenseSessionList = {
  /** The conversations, most recently active first. */
  sessions: DefenseSession[]
  /** The caps they are held to. */
  limits: DefenseLimits
}

/**
 * What a photo of a handwritten page read as.
 */
export type DefensePhotoReading = {
  /** The kept photo. */
  photoId: string
  /** Where the kept page loads from, for as long as its link lasts. */
  link: string
  /** The page written out as Markdown with LaTeX math, mistakes included, the drawings going beside it. */
  text: string
}

/**
 * Where kept pages load from, by the kept photo's id, each for as long as its link lasts.
 */
export type DefensePhotoLinks = Readonly<Record<string, string>>

/**
 * A student's live phone photo handoff code, as the API answers.
 */
export type DefensePhotoHandoffCode = {
  /** The secret the phone sends its photos by. */
  code: string
  /** When the code stops working, as an ISO 8601 instant. */
  expiresAt: string
}

/**
 * What a photo sent through a handoff code read as, and the problem it went to, as the API answers.
 */
export type HandoffPhotoSent = {
  /** What the photo read as. */
  reading: DefensePhotoReading
  /** The problem the code pointed at when the API took the photo. */
  target: NamedDefenseTarget
}

/**
 * What a photo sent through a handoff code read as, the problem it went to beside its text.
 */
export type HandoffPhotoReading = DefensePhotoReading & Pick<HandoffPhotoSent, 'target'>

/**
 * Where a live handoff code sends photos now, and until when it works.
 */
type PhotoHandoffTarget = {
  /** The problem photos go to now. */
  target: NamedDefenseTarget
  /** When the code stops working, as an ISO-8601 string. */
  expiresAt: string
}

/**
 * What a phone holding a handoff code is told about it.
 */
export type PhotoHandoffCheck = {
  /** Where the code sends photos now, and until when. */
  handoff: PhotoHandoffTarget
  /** The most pixels a photo keeps along its longer side once read, as {@link DefenseLimits.photoLongEdge} has it. */
  photoLongEdge: number
}

/**
 * A page the student's phone sent, read, as a composer on the problem it went to takes it.
 */
export type DefensePhotoHandoffPage = DefensePhotoReading & {
  /** When the phone says the photo was taken, as an ISO 8601 instant. */
  capturedAt: string
}

/**
 * The pages the student's phone sent to one problem that no composer had taken yet, now taken, and whether their
 * code still works, which says whether more can come.
 */
export type DefensePhotoHandoffPages = {
  /** The pages, in the order they were taken on the phone. */
  pages: readonly DefensePhotoHandoffPage[]
  /** Whether the student has a handoff code that still works. */
  hasLiveCode: boolean
}

/**
 * An archive problem a conversation was held against, named as well as addressed: nothing on the reader's
 * side can name a competition still under embargo.
 */
export type NamedProblemTarget = {
  /** The discriminant. */
  kind: 'problem'
  /** The problem being defended. */
  problemId: string
  /** What addresses the competition it was set in, in the language the target is named in. */
  competitionSlug: string
  /** URL-safe identifier, unique across the archive. */
  slug: string
  /** Where the problem comes from. */
  source: ProblemSource
}

/**
 * A proposal a conversation was held against: a problem the selection still holds, named by what the
 * reviewers quote it by.
 */
export type NamedProposalTarget = {
  /** The discriminant. */
  kind: 'proposal'
  /** The problem being defended, which is also the proposal's id. */
  problemId: string
  /** The slug of the organization whose pool the proposal is in. */
  organizationSlug: string
  /** URL-safe identifier, unique across the archive. */
  slug: string
  /** The number the reviewers quote it by, unique within its organization's pool. */
  number: number
  /** The working name, never shown to a student. */
  title: string
}

/**
 * What a conversation was held against, as a surface reading conversations back names it. Exactly one arm
 * applies to any one conversation.
 */
export type NamedDefenseTarget = NamedHandoutTarget | NamedProblemTarget | NamedProposalTarget

/**
 * One of a user's defenses as it appears in their cross-problem list: a summary of what it was about, when it
 * last moved, and where the student got to. It carries no turns.
 */
export type DefenseSessionListItem = {
  /** Stable identifier. */
  id: string
  /** What this defense is about. */
  target: NamedDefenseTarget
  /** The problem statement as it stood when the session was started. */
  statement: string
  /** When something was last said in the conversation, as an ISO-8601 string. */
  lastActivityAt: string
  /** The student's most recent message; null when the session has none. */
  lastStudentMessage: string | null
  /** Whether the student is graded on the conversation, as {@link DefenseSession.isGraded} has it. */
  isGraded: boolean
}

/**
 * Open on the most recently active conversation held against the problem, if there is one.
 */
type OpenNewestDefense = {
  /** The discriminant. */
  kind: 'newest'
}

/**
 * Open on one named conversation.
 */
type OpenNamedDefense = {
  /** The discriminant. */
  kind: 'named'
  /** Which conversation to open. */
  sessionId: string
}

/**
 * Open on a blank conversation, leaving whatever is already saved where it is.
 */
type OpenFreshDefense = {
  /** The discriminant. */
  kind: 'fresh'
}

/**
 * Which conversation the chat opens on.
 *
 * Its own member for a blank one rather than an absent id: a surface that starts second conversations needs
 * to say "not the newest, a new one", which no id and no absence of one can spell.
 */
export type DefenseOpening = OpenNewestDefense | OpenNamedDefense | OpenFreshDefense

/**
 * The problem a defense is held against. The reasoning it is measured against never reaches the client:
 * the backend resolves the statement, reference and hints from the target itself, and the statement here
 * is only the copy the chat shows alongside the conversation.
 */
export type DefenseProblem = {
  /** What this problem is: a handout's environment, or a competition's problem. */
  target: DefenseTarget
  /** The problem statement as markdown/math source. */
  statement: string
}

/**
 * The student's turn as every turn request carries it, and the way to stop it.
 */
type SubmittedTurn = {
  /** The student's turn as markdown/math source. */
  content: string
  /** The photos whose text the turn carries, in page order. */
  photoIds: readonly string[]
  /** Aborts the in-flight round-trip when the student stops the turn, or the conversation moves on without it. */
  signal: AbortSignal
}

/**
 * A request to open a brand-new defense session with the student's first turn: the backend mints the
 * session (its id comes back on the response), seeds it with the examiner's greeting, saves the turn,
 * and answers it in one round-trip. Only the target rides along — the backend looks the problem itself
 * up from it.
 */
type StartDefenseTurnRequest = SubmittedTurn & {
  /** Marks the request that opens a new session. */
  kind: 'start'
  /** What the new session is about. */
  target: DefenseTarget
}

/**
 * A request to advance an open defense session by one turn: the backend saves the student's turn,
 * answers it, and returns the grown session in one round-trip.
 */
type ContinueDefenseTurnRequest = SubmittedTurn & {
  /** Marks a request against an existing session. */
  kind: 'continue'
  /** The open session's id. */
  sessionId: string
}

/**
 * A request to advance a defense conversation by one turn: {@link StartDefenseTurnRequest} to open a
 * new session, or {@link ContinueDefenseTurnRequest} to grow an open one.
 */
export type DefenseTurnRequest = StartDefenseTurnRequest | ContinueDefenseTurnRequest

/**
 * Frontend mirror of AiConsentDto from the backend: where the student stands on acknowledging that
 * Mathilda is not a person and that conversations with her are stored and read.
 */
export type MathildaConsent = {
  /** When they acknowledged it, as an ISO-8601 string; null while they have yet to. */
  consentedAt: string | null
}

/**
 * Where the reader stands on the {@link MathildaConsent}, as far as the frontend can tell. The last member
 * is the read itself having failed, which leaves neither answer in hand and so is not a refusal.
 */
export type MathildaConsentStatus = 'loading' | 'given' | 'missing' | 'unknown'
