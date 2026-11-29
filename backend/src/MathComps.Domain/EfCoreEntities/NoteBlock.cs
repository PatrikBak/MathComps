namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One block of a <see cref="ProblemNote"/>: the ideas of one solution, or of a remark that adds an argument of its
/// own.
/// </summary>
public class NoteBlock
{
    /// <summary>
    /// Whether the block covers a solution or a remark.
    /// </summary>
    public required NoteBlockKind Kind { get; init; }

    // ReSharper disable once CollectionNeverUpdated.Global (kept: filled when a stored note is read off the database)
    /// <summary>
    /// The block's ideas, one bullet each, the most important first. A later solution's block lists only the ideas the
    /// earlier ones lack.
    /// </summary>
    public required List<NoteBullet> Bullets { get; init; }
}
