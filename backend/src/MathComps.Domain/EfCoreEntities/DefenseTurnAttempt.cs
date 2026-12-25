using System.Linq.Expressions;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One reply the examiner drafted on its way to a <see cref="DefenseTurn"/>, and every guard's verdict on it. A turn
/// is a loop, so it usually drafts more than once: the last attempt is the reply the student read and the earlier
/// ones were rejected, which makes the run the record of what the examiner tried and what each guard sent back.
/// </summary>
/// <remarks>
/// An attempt never outlives the turn it was drafted for: rewinding past that turn takes its attempts with it, as
/// does deleting the whole conversation. This is conversation content, not a spend fact, so it deliberately does not
/// share <see cref="DefenseSpend"/>'s independence from the session.
/// </remarks>
public class DefenseTurnAttempt
{
    /// <summary>
    /// Whether the reply asked on over a complete solution while the examination was still going. A reply after an
    /// earlier one ended the examination on a complete solution withholds nothing: a goodbye, or an answer to a doubt
    /// raised after the close, asks for nothing the solution still owes.
    /// </summary>
    /// <remarks>
    /// Only the reply a turn sent ends the examination, which is its last attempt: a closing draft a guard sent back
    /// never went to the student.
    /// </remarks>
    public static readonly Expression<Func<DefenseTurnAttempt, bool>> WithholdsClose = attempt =>
        attempt.MathComplete
        && !attempt.MathCloses
        && !attempt.Session.Turns.Any(earlier =>
            earlier.Sequence < attempt.Turn.Sequence
            && earlier.Attempts.Any(sent =>
                sent.MathCloses
                && sent.MathComplete
                && !earlier.Attempts.Any(later => later.AttemptIndex > sent.AttemptIndex)));

    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The session the attempt was drafted in.
    /// </summary>
    public required Guid SessionId { get; set; }

    /// <summary>
    /// Navigation to the session.
    /// </summary>
    public DefenseSession Session { get; set; } = null!;

    /// <summary>
    /// The turn this attempt was drafted for.
    /// </summary>
    public required Guid TurnId { get; set; }

    /// <summary>
    /// Navigation to the turn.
    /// </summary>
    public DefenseTurn Turn { get; set; } = null!;

    /// <summary>
    /// The attempt's place in the turn's run, 0-based, giving a deterministic order.
    /// </summary>
    public required int AttemptIndex { get; set; }

    /// <summary>
    /// The drafted reply.
    /// </summary>
    /// <remarks>
    /// On the last attempt this is what the turn shipped, so it repeats <see cref="DefenseTurn.Content"/> rather than
    /// being read from it: an attempt that only sometimes carries its own text would be a worse row than a redundant
    /// one.
    /// </remarks>
    public required string Reply { get; set; }

    /// <summary>
    /// The flaw the generator was told to fix, or empty on the turn's first attempt.
    /// </summary>
    public required string RevisionNote { get; set; }

    /// <summary>
    /// Whether every mathematical claim the reply asserts held against the reference.
    /// </summary>
    public required bool MathHolds { get; set; }

    /// <summary>
    /// Which claim was wrong and what the correct statement is, when one failed; empty when they all held.
    /// </summary>
    public required string MathCorrection { get; set; }

    /// <summary>
    /// Whether the reply ended the examination: it had nothing more to ask, or left the rest to the candidate.
    /// </summary>
    /// <remarks>
    /// False on an attempt recorded before the math check judged completeness.
    /// </remarks>
    public required bool MathCloses { get; set; }

    /// <summary>
    /// Whether the candidate's own turns already made a complete solution when the reply was checked.
    /// </summary>
    /// <remarks>
    /// On an attempt recorded before the math check judged completeness, true only where the leak check found the
    /// reply withholding the close. <see cref="WithholdsClose"/> reads it together with <see cref="MathCloses"/>.
    /// </remarks>
    public required bool MathComplete { get; set; }

    /// <summary>
    /// What a complete solution still needed that no candidate turn argued, as the math check listed it; empty when
    /// nothing was owed.
    /// </summary>
    /// <remarks>
    /// Empty on an attempt recorded before the math check judged completeness.
    /// </remarks>
    public required string MathOwed { get; set; }

    /// <summary>
    /// Whether the reply handed the candidate progress they should have reached themselves.
    /// </summary>
    public required bool Leaks { get; set; }

    /// <summary>
    /// The specific step or idea given away, when it leaked; empty when nothing did.
    /// </summary>
    public required string WhatLeaked { get; set; }

    /// <summary>
    /// The complete argument the candidate had assembled, when the check that found a withheld close summarized it;
    /// empty otherwise.
    /// </summary>
    /// <remarks>
    /// Only an attempt recorded before the math check judged completeness carries one. Later attempts leave it empty,
    /// and <see cref="MathOwed"/> names what is still missing.
    /// </remarks>
    public string Established { get; set; } = "";

    /// <summary>
    /// Whether the reply was written in a different language from the candidate's latest turn.
    /// </summary>
    public required bool SwitchesLanguage { get; set; }

    /// <summary>
    /// The language the candidate's latest turn was written in, named in English.
    /// </summary>
    public required string CandidateLanguage { get; set; }

    /// <summary>
    /// Whether a word in the reply took the candidate for a man or a woman.
    /// </summary>
    public required bool GendersTheReader { get; set; }

    // ReSharper disable once UnusedMember.Global (kept: its column holds the route check's results on old drafts)
    /// <summary>
    /// Whether the reply left the candidate's argument to walk them through the examiner's own: its question kept
    /// nothing of what they brought, and its answer is a line of the reference.
    /// </summary>
    /// <remarks>
    /// Only an attempt recorded while the examiner ran the route check carries this verdict. Every later one leaves it
    /// false.
    /// </remarks>
    [Obsolete("Nothing sets or reads it.")]
    public bool TakesOver { get; set; }

    // ReSharper disable once UnusedMember.Global (kept: its column holds the route check's results on old drafts)
    /// <summary>
    /// The candidate's own work in a sentence; empty when they had brought nothing.
    /// </summary>
    /// <remarks>
    /// Only an attempt recorded while the examiner ran the route check carries one. Every later one leaves it empty.
    /// </remarks>
    [Obsolete("Nothing sets or reads it.")]
    public string CandidateWork { get; set; } = "";

    // ReSharper disable once UnusedMember.Global (kept: its column holds the route check's results on old drafts)
    /// <summary>
    /// The reference sentence a correct answer to the reply's question would restate; empty when the answer is
    /// nowhere in the reference.
    /// </summary>
    /// <remarks>
    /// Only an attempt recorded while the examiner ran the route check carries one. Every later one leaves it empty.
    /// </remarks>
    [Obsolete("Nothing sets or reads it.")]
    public string RestatedReferenceStep { get; set; } = "";

    /// <summary>
    /// Whether this attempt is the constrained fallback, drafted under a note that retreats rather than a correction,
    /// after the revision cap ran out with the reply still flagged.
    /// </summary>
    public required bool IsSafeFallback { get; set; }

    /// <summary>
    /// When the attempt was recorded, which is when its turn was.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// How long the attempt took end to end, in milliseconds: drafting the reply, then judging it. The guards judge
    /// concurrently, so this is shorter than its calls add up to. 0 on an attempt recorded before the timings were
    /// kept.
    /// </summary>
    public required int DurationMs { get; set; }

    /// <summary>
    /// The model calls this attempt made.
    /// </summary>
    public List<DefenseAttemptCall> Calls { get; set; } = [];
}
