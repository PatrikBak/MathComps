using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// The rules a change to a grade follows: what it leaves the grade as, which changes are refused, and when the
/// version it writes is stamped.
/// </summary>
internal static class GradeChanges
{
    /// <summary>
    /// A grade nobody has touched: no mark, no help, nothing written, nothing settled.
    /// </summary>
    public static GradeState Blank { get; } = new(null, 0, string.Empty, false);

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
    /// <param name="current">The grade the version builds on, or null where nobody has graded yet.</param>
    /// <param name="now">The present, to the microsecond the database keeps.</param>
    /// <returns>When the version is written.</returns>
    public static DateTimeOffset NextVersionAt(GradeDto? current, DateTimeOffset now) =>
        // Now, or just past the version it builds on where the clock is not past that
        current is not null && current.UpdatedAt >= now ? current.UpdatedAt.AddMicroseconds(1) : now;

    /// <summary>
    /// What one grade holds, apart from who wrote it and when: what a change is applied to and compared by.
    /// </summary>
    /// <param name="Mark"><inheritdoc cref="HostedGrade.Mark" path="/summary"/></param>
    /// <param name="Help"><inheritdoc cref="HostedGrade.Help" path="/summary"/></param>
    /// <param name="InternalComment"><inheritdoc cref="HostedGrade.InternalComment" path="/summary"/></param>
    /// <param name="IsFinal"><inheritdoc cref="HostedGrade.IsFinal" path="/summary"/></param>
    public sealed record GradeState(int? Mark, int Help, string InternalComment, bool IsFinal);
}
