namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One run of a model over a set of problems, which wrote either notes on their solutions or tags. The notes and tags
/// a run wrote point back at it, so each one says which model wrote it, at what effort and under which prompt.
/// </summary>
public class ModelRun
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// What the run wrote.
    /// </summary>
    public required ModelRunOutput Output { get; set; }

    /// <summary>
    /// The model the run ran on, by the id its caller named it with.
    /// </summary>
    public required string Model { get; set; }

    /// <summary>
    /// The reasoning-effort level the run asked for, or null when it asked for none.
    /// </summary>
    public required string? ReasoningEffort { get; set; }

    /// <summary>
    /// The prompt the run's model was sent, with the input each batch fills in left as its placeholders.
    /// </summary>
    public required string Prompt { get; set; }

    /// <summary>
    /// When the run's output was complete.
    /// </summary>
    public required DateTimeOffset FinishedAt { get; set; }
}
