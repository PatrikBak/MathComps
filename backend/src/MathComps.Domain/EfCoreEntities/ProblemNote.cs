namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// A note on a problem's solutions: every idea they use, each with what it is used for, and a mark on the ones that
/// crack the problem. A run writes it, and a problem has one at most.
/// </summary>
public class ProblemNote
{
    /// <summary>
    /// FK to the problem, which is also this row's key: a problem has one note.
    /// </summary>
    public required Guid ProblemId { get; set; }

    /// <summary>
    /// Navigation to the problem.
    /// </summary>
    public Problem Problem { get; set; } = null!;

    /// <summary>
    /// FK to the run that wrote the note.
    /// </summary>
    public required Guid RunId { get; set; }

    /// <summary>
    /// Navigation to the run.
    /// </summary>
    public ModelRun Run { get; set; } = null!;

    /// <summary>
    /// The note's blocks: one per solution, in the order the solutions come, and one per remark that adds an argument
    /// of its own.
    /// </summary>
    public required List<NoteBlock> Blocks { get; set; }
}
