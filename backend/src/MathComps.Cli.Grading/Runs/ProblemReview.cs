using System.Text.Json.Serialization;
using MathComps.Infrastructure.Services.Admin;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// What whoever checks a run before the upload needs about one problem, beside the results.
/// </summary>
/// <param name="Problem">The problem's slug.</param>
/// <param name="SchemeBefore">
/// The scheme the graders started from; null when the run wrote the scheme and nothing changed it.
/// </param>
/// <param name="Calls">The judgment calls of a scheme the run wrote.</param>
/// <param name="Solutions">The solutions the run marked.</param>
public sealed record ProblemReview(
    string Problem,
    // Written even when null, so the file says there is no earlier scheme to compare with
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SchemeBefore,
    IReadOnlyList<string> Calls,
    IReadOnlyList<SolutionReview> Solutions);

/// <summary>
/// How one solution got to its mark.
/// </summary>
/// <param name="EntryId"><inheritdoc cref="StudentSolution" path="/param[@name='EntryId']"/></param>
/// <param name="History">The mark after each step which graded it.</param>
/// <param name="Requests">What its graders asked of the scheme, in the order asked.</param>
public sealed record SolutionReview(
    Guid EntryId, IReadOnlyList<GradeStep> History, IReadOnlyList<ReviewRequest> Requests);

/// <summary>
/// The mark one step of the run gave a solution.
/// </summary>
/// <param name="Step">The name of the step.</param>
/// <param name="Mark">The suggested mark.</param>
/// <param name="Help">The part of the mark that is the examiner's help.</param>
public sealed record GradeStep(string Step, int Mark, int Help);

/// <summary>
/// One request of a grader, with what became of it.
/// </summary>
/// <param name="Kind"><inheritdoc cref="SchemeRequest" path="/param[@name='Kind']"/></param>
/// <param name="Why"><inheritdoc cref="SchemeRequest" path="/param[@name='Why']"/></param>
/// <param name="SchemeMark"><inheritdoc cref="SchemeRequest" path="/param[@name='SchemeMark']"/></param>
/// <param name="Answer">The scheme keeper's answer; null when nobody ruled on the request.</param>
public sealed record ReviewRequest(
    string Kind,
    string Why,
    int? SchemeMark,
    // Written even when null, so the file says nobody ruled on the request
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Answer);
