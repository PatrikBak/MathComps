namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// What a <see cref="ModelRun"/> wrote.
/// </summary>
public enum ModelRunOutput
{
    // ReSharper disable once UnusedMember.Global (kept: what a run that wrote notes is, read off the database)
    /// <summary>
    /// Notes on the problems' solutions, one <see cref="ProblemNote"/> per problem.
    /// </summary>
    Notes,

    /// <summary>
    /// Tags on the problems.
    /// </summary>
    Tags,
}
