namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One idea a <see cref="NoteBlock"/> lists, used by the block's solution or remark.
/// </summary>
public class NoteBullet
{
    // ReSharper disable once UnusedMember.Global (kept: a part of a stored note, read off the database)
    /// <summary>
    /// The idea's name: the one a coach would use, or a short made-up one where there is none.
    /// </summary>
    public required string Idea { get; init; }

    // ReSharper disable once UnusedMember.Global (kept: a part of a stored note, read off the database)
    /// <summary>
    /// What the idea is used for in the block's solution or remark, in a few words.
    /// </summary>
    public required string Detail { get; init; }

    // ReSharper disable once UnusedMember.Global (kept: a part of a stored note, read off the database)
    /// <summary>
    /// Whether the idea is one of the one or two that crack the problem, the step a solver has to find.
    /// </summary>
    public required bool IsKey { get; init; }
}
