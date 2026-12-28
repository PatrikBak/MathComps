using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// Results of one problem that have been checked.
/// </summary>
internal abstract record CheckedResults;

/// <summary>
/// Results with something wrong.
/// </summary>
/// <param name="Refusals">Everything wrong with them.</param>
internal sealed record RejectedResults(IReadOnlyList<UploadRefusal> Refusals) : CheckedResults;

/// <summary>
/// Results fit to be written.
/// </summary>
/// <param name="PreGrading">The run's row.</param>
/// <param name="Proposals">Each proposal's row, with its lines and remarks.</param>
/// <param name="Uploaded">Each proposal in short.</param>
internal sealed record AcceptedResults(
    PreGrading PreGrading,
    IReadOnlyList<GradeProposal> Proposals,
    IReadOnlyList<UploadedProposal> Uploaded) : CheckedResults;
