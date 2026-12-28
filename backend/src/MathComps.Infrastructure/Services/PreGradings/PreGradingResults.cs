using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// The AI graders' results for one problem.
/// </summary>
/// <param name="Problem">The problem's slug.</param>
/// <param name="GitCommit"><inheritdoc cref="PreGrading.GitCommit" path="/summary"/></param>
/// <param name="FinishedAt"><inheritdoc cref="PreGrading.FinishedAt" path="/summary"/></param>
/// <param name="Scheme"><inheritdoc cref="PreGrading.Scheme" path="/summary"/></param>
/// <param name="Proposals">The grades proposed, one per solution.</param>
public record PreGradingResults(
    string Problem,
    string GitCommit,
    DateTimeOffset FinishedAt,
    string Scheme,
    IReadOnlyList<GradeProposalResult> Proposals);
