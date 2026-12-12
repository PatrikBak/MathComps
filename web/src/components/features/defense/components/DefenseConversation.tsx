'use client'

import { useAuth } from '@clerk/nextjs'
import { Plus, X } from 'lucide-react'
import { useLocale, useTranslations } from 'next-intl'
import { useMemo } from 'react'

import type { TurnRole } from '@/components/domain/defense/turn-role'
import { ProblemBand } from '@/components/domain/problem/ProblemBand'
import { CompetitionClock } from '@/components/features/hosted-competitions/components/CompetitionClock'
import type { AreaEntry } from '@/components/features/hosted-competitions/model/hosted-competition-state'
import { Button } from '@/components/shared/components/Button'
import { ConfirmDialog } from '@/components/shared/components/ConfirmDialog'
import { MATHILDA_NAME } from '@/constants/mathilda'
import type { Locale } from '@/i18n/i18n'

import { useDefenseCompetitionMode } from '../hooks/use-defense-competition-mode'
import { useDefenseConversation } from '../hooks/use-defense-conversation'
import { useDefenseCopy } from '../hooks/use-defense-copy'
import { useDefenseFeedback } from '../hooks/use-defense-feedback'
import { useDefensePraise } from '../hooks/use-defense-praise'
import { useDefenseTurnControls } from '../hooks/use-defense-turn-controls'
import { useMathildaConsent } from '../hooks/use-mathilda-consent'
import { resolveComposerState } from '../model/defense-composer-state'
import { defenseTargetKey, isSubjectReachable, toWireTarget } from '../model/defense-target'
import type { DefenseOpening, DefenseProblem, Turn } from '../model/defense-types'
import { DefenseComposer } from './DefenseComposer'
import { DefenseFeedbackDialogs } from './DefenseFeedbackDialogs'
import { DefenseFeedbackPrompt } from './DefenseFeedbackPrompt'
import { DefenseHintSlot } from './DefenseHintSlot'
import { DefenseHistoryMenu } from './DefenseHistoryMenu'
import { DefenseTranscript } from './DefenseTranscript'
import { EditedSinceNote } from './EditedSinceNote'

/**
 * Props for the {@link DefenseConversation}.
 */
type DefenseConversationProps = {
  /** The problem being defended. */
  problem: DefenseProblem
  /** Closes the conversation. */
  onClose: () => void
  /**
   * Which conversation to open on. Stable for the life of the mount: it is opened once, so showing a
   * different defense means mounting a new conversation.
   */
  opening: DefenseOpening
  /**
   * The competition entry this defense is being argued inside, or null where nothing of the reader's own is
   * being spent on it.
   */
  entry: AreaEntry | null
}

/**
 * The shortest conversation there is an outcome to answer for: the examiner's opener, a first turn of the student's,
 * and the reply to it. Anything shorter has not been a defense yet.
 */
const TURNS_WORTH_ANSWERING_FOR = 3

/**
 * How tall the empty composer stands before what is typed into it grows it.
 *
 * As low as it goes without moving the shared editor's own floor. A turn longer than it scrolls, and the
 * composer's expand-and-preview is where a full write-up is written.
 */
const COMPOSER_MIN_HEIGHT_PX = 120

/**
 * The defense chat, mounted against the problem it is about.
 *
 * {@link DefenseConversationForTarget} builds its conversation once per mount and keeps writing under the
 * problem it was built with, so a defense about another problem is another mount. Keying on the target is
 * what makes that hold wherever the chat is opened from. The key is read off the wire target, which leaves
 * the reader out, so a session expiring mid-chat keeps the transcript the student is part-way through arguing.
 */
export function DefenseConversation(props: DefenseConversationProps) {
  return (
    <DefenseConversationForTarget
      key={defenseTargetKey(toWireTarget(props.problem.target))}
      {...props}
    />
  )
}

/**
 * The defense chat body: a student argues their solution to a problem and the examiner probes it turn by turn.
 * Reuses the shared rich-math editor as the composer and renders the exchange as an annotated transcript. Rendered
 * into a full-height modal panel its caller owns, so a surface already showing a modal can swap it in without
 * stacking dialogs.
 *
 * What a defense is argued against is resolved from the target it names, a handout's environment or a
 * competition's problem, so starting a fresh one takes the target and nothing else, wherever the
 * conversation was opened from.
 */
function DefenseConversationForTarget({
  problem,
  onClose,
  opening,
  entry,
}: DefenseConversationProps) {
  // Defense-surface copy
  const t = useTranslations('defense')

  // Shared modal chrome copy
  const tModal = useTranslations('ui.modal')

  // The active locale
  const locale = useLocale() as Locale

  // Auth state
  const { isLoaded: isAuthLoaded, isSignedIn } = useAuth()

  // The student's standing acknowledgement of what talking to Mathilda entails, and the call that records it
  const consent = useMathildaConsent()

  // The live conversation, its examiner-driven send flow, and this problem's session history
  const {
    turns,
    isThinking,
    sessions,
    limits,
    hint,
    history,
    openingStatus,
    retrySessions,
    currentSessionId,
    isGraded,
    currentFeedback,
    reports,
    conversationEpoch,
    send,
    sendHint,
    stop,
    startNew,
    resume,
    setFeedback,
    setReport,
    clearReport,
    deleteSession,
    rewind,
  } = useDefenseConversation({ problem, opening })

  // The examiner's greeting
  const { opener } = useDefenseCopy()

  // What the transcript shows. A conversation the backend has not saved yet gets the greeting put in front
  // of it; a saved one already carries its own as turn 0, and the two swap in the same state write
  const shownTurns = useMemo(
    (): readonly Turn[] =>
      // An unsaved conversation, with the greeting known
      currentSessionId === null && opener !== null
        ? [{ id: null, createdAt: null, role: 'examiner', content: opener }, ...turns]
        : turns,
    [currentSessionId, opener, turns]
  )

  // Reporting one of the examiner's replies and answering for the conversation as a whole, either of which
  // can be taken back again
  const { report, answer } = useDefenseFeedback({
    currentSessionId,
    currentFeedback,
    reports,
    setReport,
    clearReport,
    setFeedback,
  })

  // Praising one of the examiner's replies, one tap on and another off
  const praise = useDefensePraise({ currentSessionId, reports, setReport, clearReport })

  // The composer, and the controls that act on the conversation around it
  const turn = useDefenseTurnControls({
    turns: shownTurns,
    isThinking,
    conversationEpoch,
    send,
    sendHint,
    stop,
    rewind,
    deleteSession,
    target: problem.target,
    photoLongEdge: limits?.photoLongEdge ?? null,
    maxPhotosPerMessage: limits?.maxPhotosPerMessage ?? null,
  })

  // Where this conversation stands against the entry's clock
  const competitionMode = useDefenseCompetitionMode({ competition: entry, turns: shownTurns })

  // Feedback, on one reply or on the whole conversation, is offered only on a saved one and never mid-turn;
  // a session id only ever names one the signed-in viewer owns, so there's no one else's to speak about.
  // Unknown caps mean the history hasn't arrived, and a report would have no cap to hold its comment to
  const canGiveFeedback = !isThinking && currentSessionId !== null && limits !== null

  // Rewinding takes the same conditions and one more, since it drops turns rather than speaking about them:
  // what the student argued in a graded conversation is what they are marked on, so nothing may rewrite it
  const canRewind = canGiveFeedback && !isGraded

  // Whether the conversation has enough behind it to be worth summing up, or was already summed up, which
  // keeps a standing answer reachable to revise however short a rewind has left the conversation.
  const canAnswer =
    canGiveFeedback && (shownTurns.length >= TURNS_WORTH_ANSWERING_FOR || currentFeedback !== null)

  // How many more messages the conversation has room for, or null while the caps are unknown. One still in
  // flight counts against it: it is written the moment it's sent, whatever the examiner then makes of it
  const messagesLeft =
    limits === null
      ? null
      : limits.maxMessagesPerDefense - shownTurns.filter((turn) => turn.role === 'candidate').length

  // Whether a fresh defense would have anything to be argued against
  const canStartFresh = isSubjectReachable(problem.target, locale)

  // Whether there's a conversation worth resetting: an open session, or a fresh one the student has
  // already started, which is a sent or in-flight turn of their own. The greeting is nobody's turn, so
  // this counts the conversation's own rather than what the transcript shows. A pristine blank chat has
  // nothing to start over.
  const canStartNew = canStartFresh && (currentSessionId !== null || turns.length > 0)

  // Whether this is a blank conversation opened beside ones already saved
  const isFreshBesideSaved = currentSessionId === null && turns.length === 0 && sessions.length > 0

  // The open conversation as the history holds it. Absent while a fresh one is unsaved, and until the history
  // read after its first turn lands, when the problem's own statement is the one it was started on anyway
  const openSession = sessions.find((session) => session.id === currentSessionId)

  // What the composer area currently is
  const composerState = resolveComposerState({
    isAuthSettled: isAuthLoaded,
    // Undefined until the account settles, which isAuthSettled answers
    isSignedIn: isSignedIn === true,
    history: history.kind,
    opening: openingStatus.kind,
    consentStatus: consent.status,
    isThinking,
    messagesLeft,
    competition: entry === null ? null : { isGraded },
  })

  // Whether the hint slot stands under Mathilda's latest reply: the student could write a turn now, Mathilda is not
  // answering one, and whether a hint can be asked is known
  const isHintOffered = composerState.kind === 'open' && !isThinking && hint !== null

  // The localized label for each turn's author
  const roleLabels: Record<TurnRole, string> = {
    examiner: MATHILDA_NAME,
    candidate: t('roles.student'),
  }

  return (
    <>
      {/* The header: who is examining, and the conversation's controls */}
      <div className="flex items-center gap-3 border-b border-hairline px-4 py-2 sm:px-5">
        {/* Who the student is talking to. What she is gets said where there is room for the whole of it:
            truncated to a letter and an ellipsis it says nothing and still takes the width */}
        <div className="flex min-w-0 items-baseline gap-2">
          <span className="shrink-0 text-base font-bold text-foreground sm:text-lg">
            {MATHILDA_NAME}
          </span>
          <span className="hidden truncate text-xs text-muted sm:inline">
            {t(entry === null ? 'roleTutor' : 'roleOpponent')}
          </span>
        </div>

        {/* How long the entry has left, which the page behind this modal is no longer there to say */}
        {entry?.kind === 'sat' && (
          <CompetitionClock
            endsAt={entry.endsAt}
            now={competitionMode.now}
            wasHandedIn={entry.wasHandedIn}
          />
        )}

        {/* The conversation's controls, at the trailing edge */}
        <div className="ml-auto flex items-center gap-2">
          {/* Start a fresh defense */}
          {canStartNew && (
            <Button
              variant="secondary"
              size="sm"
              onClick={startNew}
              aria-label={t('newDefense')}
              className="gap-1.5 px-2.5 text-xs"
            >
              <Plus size={14} />
              <span className="hidden sm:inline">{t('newDefense')}</span>
            </Button>
          )}

          {/* Browse this problem's defenses, offered once one is saved */}
          {sessions.length > 0 && (
            <DefenseHistoryMenu
              sessions={sessions}
              currentSessionId={currentSessionId}
              onSelect={resume}
              onDelete={turn.removeSession}
            />
          )}

          {/* Close the conversation */}
          <Button variant="ghost" size="icon" onClick={onClose} aria-label={tModal('close')}>
            <X size={20} />
          </Button>
        </div>
      </div>

      {/* The note that the problem has been edited since the open conversation started */}
      {openSession?.hasOlderStatement === true && <EditedSinceNote />}

      {/* Re-readable problem statement, as the open conversation is argued against it */}
      <ProblemBand statement={openSession?.statement ?? problem.statement} height="shared" />

      {/* The conversation so far */}
      <DefenseTranscript
        turns={shownTurns}
        conversationKey={conversationEpoch}
        roleLabels={roleLabels}
        isThinking={isThinking}
        reports={reports}
        onRewindTurn={canRewind ? turn.requestRewind : null}
        onReportTurn={canGiveFeedback ? report.open : null}
        onPraiseTurn={canGiveFeedback ? praise.toggle : null}
        dividers={
          competitionMode.firstUncountedTurnId === null
            ? []
            : [
                {
                  turnId: competitionMode.firstUncountedTurnId,
                  label: t('competitionClockDivider'),
                },
              ]
        }
        unreadMark={null}
        noteMark={null}
        // A rejected draft is what a guard kept from the student, so their own view never offers one
        draftsMark={null}
        // How long each turn took is review data. The examiner's reads to a student as an apology for the wait,
        // and their own as being watched
        turnDurationsMs={null}
        // The student sent their pages whole, so their chat shows only those; the drawings cut out of them are
        // what Mathilda is handed
        showsDrawings={false}
        // The way to ask for a hint, standing where the student's next turn goes
        afterTurns={
          isHintOffered ? (
            <DefenseHintSlot hint={hint} onAsk={() => void turn.askForHint()} />
          ) : null
        }
        footer={
          canAnswer || isFreshBesideSaved ? (
            <div className="flex flex-col items-center gap-2">
              {/* How the conversation went */}
              {canAnswer && (
                <DefenseFeedbackPrompt isAnswered={currentFeedback !== null} onOpen={answer.open} />
              )}

              {/* What starting over leaves behind */}
              {isFreshBesideSaved && (
                <p className="text-center text-[11px] text-muted">{t('freshStartNote')}</p>
              )}
            </div>
          ) : null
        }
      />

      {/* Confirmation for a rewind, before the tail is permanently dropped */}
      <ConfirmDialog
        isOpen={turn.rewindTarget !== null}
        onClose={turn.cancelRewind}
        onConfirm={turn.confirmRewind}
        title={t('rewindTitle')}
        message={t('rewindMessage')}
        variant="danger"
      />

      {/* Everything the student can say about the conversation, and the questions before any of it comes
          off again */}
      <DefenseFeedbackDialogs
        report={report}
        answer={answer}
        currentFeedback={currentFeedback}
        limits={limits}
        isGraded={isGraded}
      />

      {/* Composer, once there is a conversation for it to write into */}
      <div className="border-t border-hairline px-4 py-2.5 sm:px-5">
        {/* What sending now costs, said where the sending happens. One line and no surface: the clock in
            the header and the line across the transcript have both already said the entry is closed, so a
            filled block repeating it a third time is a standing apology sat on top of the composer */}
        {competitionMode.hasClockExpired && (
          <p className="mb-2 text-xs text-muted">{t('competitionClockSpent')}</p>
        )}

        <DefenseComposer
          state={composerState}
          draft={turn.draft}
          onDraftChange={turn.setDraft}
          photos={turn.photos}
          target={problem.target}
          latestArrival={turn.latestArrival}
          onSend={() => void turn.sendDraft()}
          onStop={turn.stopReply}
          editorRef={turn.editorRef}
          isThinking={isThinking}
          maxCharacters={limits?.maxCandidateChars ?? null}
          maxMessages={limits?.maxMessagesPerDefense ?? null}
          onAcceptConsent={consent.accept}
          isAcceptingConsent={consent.isAccepting}
          onRetryConsent={consent.retry}
          onRetryHistory={retrySessions}
          editorMinHeightPx={COMPOSER_MIN_HEIGHT_PX}
        />
      </div>
    </>
  )
}
