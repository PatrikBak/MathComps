using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// The rules a change to a grade follows: what a grade holds and whether it is settled, what a change leaves it as,
/// which changes are refused, and when the version a change writes is stamped.
/// </summary>
internal static class GradeChanges
{
    /// <summary>
    /// What a grade's standing holds, and whether it is settled.
    /// </summary>
    /// <param name="standing">The grade where it stands.</param>
    extension(GradeStandingDto standing)
    {
        /// <summary>
        /// What the grade holds. One nobody has given holds no mark, no help and nothing written, and is not settled.
        /// </summary>
        public GradeState State =>
            // What the graders last wrote, where they wrote anything
            standing.Written is { } grade
                // Settled where the grade is final
                ? new GradeState(grade.Mark, grade.Help, grade.InternalComment, standing.IsFinal)
                // Untouched while they wrote nothing
                : new GradeState(null, 0, string.Empty, false);

        /// <inheritdoc cref="HostedGrade.IsFinal" path="/summary"/>
        public bool IsFinal => standing switch
        {
            // Only a final grade is settled
            OpenGradeDto => false,
            FinalGradeDto => true,

            // An unhandled standing is a wiring bug.
            _ => throw new ArgumentOutOfRangeException(nameof(standing), standing, "Unknown grade standing."),
        };

        /// <summary>
        /// What the graders last wrote for the grade, whether it is open or final; null while nobody has given one.
        /// </summary>
        private GradeDto? Written => standing switch
        {
            // Either stage carries what was written
            OpenGradeDto open => open.Grade,
            FinalGradeDto final => final.Grade,

            // An unhandled standing is a wiring bug.
            _ => throw new ArgumentOutOfRangeException(nameof(standing), standing, "Unknown grade standing."),
        };
    }

    /// <summary>
    /// Applies a change to a grade, refusing one that would take back a final grade or leave it breaking its rules.
    /// </summary>
    /// <param name="grade">The grade as it stands.</param>
    /// <param name="change">What changed.</param>
    /// <returns>The grade the change leaves.</returns>
    public static GradeState Apply(GradeState grade, UpdateGradeRequest change)
    {
        // The mark the change sets or takes back, or the one standing.
        var mark = change.Mark is { } markChange ? markChange.Value : grade.Mark;

        // The help the change sets, or the standing one kept within the mark.
        var help = change.Help ?? Math.Min(grade.Help, mark ?? 0);

        // A final grade stays final with a mark: unsettling it or taking its mark back is refused, correcting the mark
        // is not.
        if (grade.IsFinal && (mark is null || change.IsFinal == false))
            throw new HostedGradeFinalException();

        // Whether the grade is settled, as the change says or as it stands.
        var isFinal = change.IsFinal ?? grade.IsFinal;

        // The comment the change writes, or the standing one.
        var internalComment = change.InternalComment ?? grade.InternalComment;

        // A mark below nothing or past the ceiling is refused.
        if (mark is < 0 or > HostedGrade.MaxMark)
            throw new HostedGradeValueException();

        // Help outside nothing to the whole mark is refused.
        if (help < 0 || help > (mark ?? 0))
            throw new HostedGradeValueException();

        // A grade settled with no mark is refused.
        if (isFinal && mark is null)
            throw new HostedGradeValueException();

        // What the grade becomes.
        return new GradeState(mark, help, internalComment, isFinal);
    }

    /// <summary>
    /// Works out when a new version of a grade is written: now, unless the clock is not past the version it builds
    /// on, in which case just past that one, since the newest stamp is what makes a version the grade.
    /// </summary>
    /// <param name="current">The grade the version builds on, where it stands.</param>
    /// <param name="now">The present, to the microsecond the database keeps.</param>
    /// <returns>When the version is written.</returns>
    public static DateTimeOffset NextVersionAt(GradeStandingDto current, DateTimeOffset now) =>
        // Now, or just past the version it builds on where the clock is not past that
        current.Written is { } builtOn && builtOn.UpdatedAt >= now ? builtOn.UpdatedAt.AddMicroseconds(1) : now;

    /// <summary>
    /// What one grade holds, apart from who wrote it and when: what a change is applied to and compared by.
    /// </summary>
    /// <param name="Mark"><inheritdoc cref="HostedGrade.Mark" path="/summary"/></param>
    /// <param name="Help"><inheritdoc cref="HostedGrade.Help" path="/summary"/></param>
    /// <param name="InternalComment"><inheritdoc cref="HostedGrade.InternalComment" path="/summary"/></param>
    /// <param name="IsFinal"><inheritdoc cref="HostedGrade.IsFinal" path="/summary"/></param>
    public sealed record GradeState(int? Mark, int Help, string InternalComment, bool IsFinal);
}
