using System.Linq.Expressions;
using MathComps.Domain.Tagging;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// A tag on a problem, with who put it there: a person, a run, or neither when it came with the problem's import.
/// When a person takes a tag off, the row stays and records who did it. It keeps holding the pair, so nothing writing
/// tags later puts that tag back.
/// </summary>
public class ProblemTag
{
    /// <summary>
    /// Expression that keeps only the tags still on their problem, the ones nobody removed.
    /// </summary>
    public static readonly Expression<Func<ProblemTag, bool>> IsCurrent = problemTag => problemTag.RemovedAt == null;

    /// <summary>
    /// Builds a tag that came with its problem's import, which records neither a person nor a run.
    /// </summary>
    /// <param name="problemId">The problem tagged.</param>
    /// <param name="tag">The tag put on it.</param>
    /// <param name="addedAt">When the import put it there.</param>
    /// <returns>The tag row.</returns>
    public static ProblemTag Imported(Guid problemId, Tag tag, DateTimeOffset addedAt) =>
        // Neither origin is set, and nobody has judged whether the idea is key
        new() { ProblemId = problemId, TagId = tag.Id, TagType = tag.TagType, AddedAt = addedAt };

    /// <summary>
    /// Foreign key to the problem.
    /// </summary>
    public required Guid ProblemId { get; set; }

    /// <summary>
    /// Navigation to the problem.
    /// </summary>
    public Problem Problem { get; set; } = null!;

    /// <summary>
    /// Foreign key to the tag.
    /// </summary>
    public required Guid TagId { get; set; }

    /// <summary>
    /// Navigation to the tag.
    /// </summary>
    public Tag Tag { get; set; } = null!;

    /// <summary>
    /// The tag's type, copied onto the row so the row itself can say whether it may carry <see cref="IsKey"/>. The
    /// foreign key to the tag keeps the copy equal to the tag's own type, also when the tag is retyped.
    /// </summary>
    public required TagType TagType { get; set; }

    /// <summary>
    /// Why the tag fits the problem, in the words of whoever put it there, or null where they gave no reason.
    /// </summary>
    public string? Justification { get; set; }

    /// <summary>
    /// For a technique tag, whether the idea cracks the problem rather than serving as a side step. Null where nobody
    /// judged it, and always null on a tag of another type.
    /// </summary>
    public bool? IsKey { get; set; }

    /// <summary>
    /// Foreign key to the person who put the tag there, or null when a run did or it came with the problem's import.
    /// </summary>
    public Guid? AddedByUserId { get; set; }

    /// <summary>
    /// Navigation to the person who put the tag there.
    /// </summary>
    public User? AddedByUser { get; set; }

    /// <summary>
    /// Foreign key to the run that put the tag there, or null when a person did or it came with the problem's import.
    /// </summary>
    public Guid? AddedByRunId { get; set; }

    /// <summary>
    /// Navigation to the run that put the tag there.
    /// </summary>
    public ModelRun? AddedByRun { get; set; }

    /// <summary>
    /// When the tag was put on the problem, or null on a tag from before that was recorded.
    /// </summary>
    public DateTimeOffset? AddedAt { get; set; }

    /// <summary>
    /// When a person took the tag off the problem, or null while it is on.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; set; }

    /// <summary>
    /// Foreign key to the person who took the tag off, set exactly when <see cref="RemovedAt"/> is.
    /// </summary>
    public Guid? RemovedByUserId { get; set; }

    /// <summary>
    /// Navigation to the person who took the tag off.
    /// </summary>
    public User? RemovedByUser { get; set; }

    /// <summary>
    /// Whether the tag came with its problem's import, so neither a person nor a run stands behind it.
    /// </summary>
    public bool CameWithImport => AddedByUserId == null && AddedByRunId == null;
}
