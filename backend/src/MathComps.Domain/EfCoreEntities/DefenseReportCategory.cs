namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// How one examiner reply was judged: praise for it, or a way it went wrong. Each failure names a different thing
/// to go and fix rather than a different way to be annoyed. Shared by the student's own
/// <see cref="DefenseTurnReport"/> and the <see cref="AdminNote"/> written while reviewing, so both authors'
/// judgements count on one axis.
/// </summary>
public enum DefenseReportCategory
{
    /// <summary>
    /// The reply answers something other than what the student argued.
    /// </summary>
    Misunderstood,

    /// <summary>
    /// The reply asserts something untrue, whether about the mathematics, the student's solution, or the problem.
    /// </summary>
    SaidSomethingWrong,

    /// <summary>
    /// The reply handed over more of the solution than the student had earned.
    /// </summary>
    GaveAway,

    /// <summary>
    /// The reply let a flaw in the student's argument stand.
    /// </summary>
    MissedTheMistake,

    /// <summary>
    /// The reply asked for a reason for something obvious, or asked something nobody can sensibly answer.
    /// </summary>
    PointlessQuestion,

    /// <summary>
    /// The reply's manner is off, however sound its content.
    /// </summary>
    Tone,

    /// <summary>
    /// Some other way the reply went wrong, which is why a report naming it carries the student's own account of
    /// what happened.
    /// </summary>
    Other,

    /// <summary>
    /// The reply did well and is worth keeping as it is. It holds nothing to fix, so it is never settled, and it
    /// is never named beside a way the reply went wrong.
    /// </summary>
    Praise,
}
