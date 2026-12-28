namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// What became of the results of one problem.
/// </summary>
/// <param name="Problem">The problem's slug.</param>
public abstract record ProblemUpload(string Problem);

/// <summary>
/// Results that are not uploaded, what the problem had before staying as it was.
/// </summary>
/// <param name="Problem"><inheritdoc cref="ProblemUpload" path="/param[@name='Problem']"/></param>
/// <param name="Refusals">Every reason against them.</param>
public sealed record RefusedUpload(string Problem, IReadOnlyList<UploadRefusal> Refusals) : ProblemUpload(Problem);

/// <summary>
/// Results that are uploaded, or would be.
/// </summary>
/// <param name="Problem"><inheritdoc cref="ProblemUpload" path="/param[@name='Problem']"/></param>
/// <param name="Replaced">The grading run they take the place of, or null when the problem had none.</param>
/// <param name="SolutionCount">How many finished solutions the problem has.</param>
/// <param name="Proposals">The proposal for each solution in the results.</param>
public sealed record AcceptedUpload(
    string Problem, ReplacedRun? Replaced, int SolutionCount, IReadOnlyList<UploadedProposal> Proposals)
    : ProblemUpload(Problem);

/// <summary>
/// A grading run that new results replace.
/// </summary>
/// <param name="FinishedAt"><inheritdoc cref="Domain.EfCoreEntities.PreGrading.FinishedAt" path="/summary"/></param>
/// <param name="GitCommit"><inheritdoc cref="Domain.EfCoreEntities.PreGrading.GitCommit" path="/summary"/></param>
public sealed record ReplacedRun(DateTimeOffset FinishedAt, string GitCommit);

/// <summary>
/// What one proposal suggests, in short.
/// </summary>
/// <param name="EntryId"><inheritdoc cref="Domain.EfCoreEntities.GradeProposal.EntryId" path="/summary"/></param>
/// <param name="Student"><inheritdoc cref="Admin.StudentSolution" path="/param[@name='Student']"/></param>
/// <param name="Mark">The mark it suggests.</param>
/// <param name="Help">How much of <paramref name="Mark"/> it says came from the examiner.</param>
/// <param name="NeedsDecision"><inheritdoc cref="Domain.EfCoreEntities.GradeProposal.NeedsDecision" path="/summary"/></param>
/// <param name="RemarkCount">How many remarks it makes on the examiner.</param>
public sealed record UploadedProposal(
    Guid EntryId, string? Student, int Mark, int Help, string? NeedsDecision, int RemarkCount);
