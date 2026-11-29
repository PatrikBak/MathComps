namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// What a <see cref="NoteBlock"/> covers.
/// </summary>
public enum NoteBlockKind
{
    // ReSharper disable once UnusedMember.Global (kept: a kind of block a stored note holds, read off the database)
    /// <summary>
    /// One of the problem's solutions.
    /// </summary>
    Solution,

    // ReSharper disable once UnusedMember.Global (kept: a kind of block a stored note holds, read off the database)
    /// <summary>
    /// A remark beside the solutions that adds an argument of its own.
    /// </summary>
    Remark,
}
