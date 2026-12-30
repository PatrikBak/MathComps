using MathComps.Infrastructure.Services.Admin;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// A service that puts the AI graders' results in front of the people grading, a problem at a time.
/// </summary>
public interface IPreGradingUploadService
{
    /// <summary>
    /// Uploads the results of problems of a group. A problem's results are added beside those it has, in one go. A
    /// solution a grader holds a claim on or has marked keeps the proposal it has, and results with anything wrong
    /// change nothing.
    /// </summary>
    /// <param name="groupSlug"><inheritdoc cref="Domain.EfCoreEntities.HostedGroup.Slug" path="/summary"/></param>
    /// <param name="results">The results, one per problem.</param>
    /// <param name="dryRun">Whether to keep nothing.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>What became of each problem's results, or would on a dry run, in the order given.</returns>
    /// <exception cref="HostedGroupNotFoundException">No graded group goes by the slug.</exception>
    Task<IReadOnlyList<ProblemUpload>> UploadAsync(
        string groupSlug,
        IReadOnlyList<PreGradingResults> results,
        bool dryRun,
        CancellationToken cancellationToken = default);
}
