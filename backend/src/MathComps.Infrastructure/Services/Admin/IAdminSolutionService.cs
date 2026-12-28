namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// A service that reads the solutions of a graded hosted group: where each stands, and what each student said. A
/// solution is one student's entry and one problem of its round that they started a conversation about while the
/// entry counted. It only reads.
/// </summary>
public interface IAdminSolutionService
{
    /// <summary>
    /// Reads where every solution of a group stands.
    /// </summary>
    /// <param name="groupSlug"><inheritdoc cref="Domain.EfCoreEntities.HostedGroup.Slug" path="/summary"/></param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Every problem of the group in its order, each with its solutions.</returns>
    /// <exception cref="HostedGroupNotFoundException">No graded group goes by the slug.</exception>
    Task<IReadOnlyList<ProblemStandings>> ReadStandingsAsync(
        string groupSlug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads every finished solution of a group, with the problem's texts, the conversations that count toward its
    /// grade and what the student wrote about their own solution. Nothing the graders wrote is in it, so whoever
    /// reads it can grade without having seen theirs.
    /// </summary>
    /// <param name="groupSlug"><inheritdoc cref="Domain.EfCoreEntities.HostedGroup.Slug" path="/summary"/></param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Every problem of the group in its order, each with its solutions whose clock has stopped.</returns>
    /// <exception cref="HostedGroupNotFoundException">No graded group goes by the slug.</exception>
    Task<IReadOnlyList<ProblemSolutions>> ReadProblemsAsync(
        string groupSlug, CancellationToken cancellationToken = default);
}
