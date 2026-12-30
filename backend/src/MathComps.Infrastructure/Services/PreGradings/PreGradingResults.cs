using MathComps.Domain.EfCoreEntities;
using MathComps.Shared.Serialization;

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
    IReadOnlyList<GradeProposalResult> Proposals)
{
    /// <summary>
    /// Reads the text of a results file. A <c>\frac</c> or <c>\times</c> whose backslash was left single is kept as
    /// written.
    /// </summary>
    /// <param name="json">The file's text.</param>
    /// <returns>The results, held to their exact shape.</returns>
    /// <exception cref="System.Text.Json.JsonException">The text holds no results.</exception>
    public static PreGradingResults Parse(string json) =>
        // The escapes mended, then read strictly
        json.DoubleControlEscapes().FromStrictJson<PreGradingResults>();
}
