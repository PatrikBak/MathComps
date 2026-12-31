using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Services.Competitions;
using Microsoft.Extensions.Logging;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// Grades the hosted groups: one grade per sat entry per problem, read from every conversation the entrant
/// started about the problem while their entry counted.
/// </summary>
/// <remarks>
/// A sat entry is graded only where <see cref="HostedEntryRules.IsGraded"/> says its run is.
/// </remarks>
public interface IAdminGradingService
{
    /// <summary>
    /// Reads everything grading one group starts from.
    /// </summary>
    /// <param name="readerId">The grader reading the board, whose own claims the board marks.</param>
    /// <param name="groupSlug">What addresses the group.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>
    /// The group's name and dates, and each of its competitions with its entrants' grades and the claims on them
    /// (<see cref="GradingCompetitionDto"/>), in the order the taxonomy sets the categories out.
    /// </returns>
    /// <exception cref="HostedGroupNotFoundException">No group the site grades goes by the slug.</exception>
    Task<GradingBoardDto> GetBoardAsync(
        Guid readerId, string groupSlug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes one entrant's grade on one problem, applying only what the change carries to the grade as it
    /// stands when the write lands, so two changes to different parts of the grade arriving together both
    /// survive. Lowering the mark below the help pulls the help down to it unless the change sets the help too,
    /// and taking the mark back clears the help. A change leaving the grade as it was writes nothing.
    /// </summary>
    /// <remarks>
    /// Final is one-way: a final grade's mark can be corrected and the grade stays final, but it cannot be
    /// unsettled or have its mark taken back. A grade goes final only once its student can no longer add to the
    /// entry (<see cref="HostedEntryRules.NotesCloseAt"/>).
    ///
    /// A change making the grade final ends any claim on it (<see cref="ClaimAsync"/>).
    /// </remarks>
    /// <param name="graderId">The grader making the change.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="userId">The entrant.</param>
    /// <param name="change">What changed.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Where the grade now stands.</returns>
    /// <exception cref="HostedGradeTargetException">
    /// Nobody grades the entrant on the problem, or nothing they said about it counts.
    /// </exception>
    /// <exception cref="HostedGradeValueException">The grade the change leaves breaks its rules.</exception>
    /// <exception cref="HostedGradeFinalException">The change would take back a final grade.</exception>
    /// <exception cref="HostedGradeNotesOpenException">
    /// The change makes the grade final while its student can still comment on their solutions.
    /// </exception>
    Task<GradeStandingDto> UpdateGradeAsync(
        Guid graderId,
        Guid problemId,
        Guid userId,
        UpdateGradeRequest change,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes final every grade on one problem among the listed entrants that carries a mark and is not final yet,
    /// all of them or none. A grade with no mark, one already final, and one whose student can still add to the entry
    /// (<see cref="HostedEntryRules.NotesCloseAt"/>) is left as it stands. Each grade made final loses any claim on it
    /// (<see cref="ClaimAsync"/>).
    /// </summary>
    /// <param name="graderId">The grader making them final.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="userIds">The entrants.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The grade each listed entrant now holds on the problem, leaving out those holding none.</returns>
    Task<IReadOnlyList<StudentGradeDto>> FinalizeGradesAsync(
        Guid graderId,
        Guid problemId,
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims one entrant's grade on one problem for a grader (<see cref="HostedGradeClaim"/>). Claiming a grade the
    /// grader already holds changes nothing, and a final grade takes no claim.
    /// </summary>
    /// <param name="graderId">The grader claiming it.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="userId">The entrant.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the grader holds the claim.</returns>
    /// <exception cref="HostedGradeTargetException">
    /// Nobody grades the entrant on the problem, or nothing they said about it counts.
    /// </exception>
    /// <exception cref="HostedGradeClaimedException">Another grader holds the claim.</exception>
    /// <exception cref="HostedGradeClaimFinalException">The grade is final.</exception>
    Task ClaimAsync(Guid graderId, Guid problemId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lets go of a grader's claim on one entrant's grade on one problem. Letting go of a grade nobody holds
    /// changes nothing.
    /// </summary>
    /// <param name="graderId">The grader letting go.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="userId">The entrant.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the grader holds no claim on the grade.</returns>
    /// <exception cref="HostedGradeClaimedException">Another grader holds the claim.</exception>
    Task ReleaseAsync(Guid graderId, Guid problemId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts one change of a problem's marking scheme as seen by a grader, so no proposal shows them that change as
    /// new (<see cref="NewerGradeSchemeDto.IsNew"/>). Counting it again changes nothing.
    /// </summary>
    /// <param name="graderId">The grader who saw it.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="schemeSince">When the scheme the change starts from took its text.</param>
    /// <param name="newerSchemeSince">When the scheme the change leads to took its text.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the change counts as seen.</returns>
    Task MarkSchemeSeenAsync(
        Guid graderId,
        Guid problemId,
        DateTimeOffset schemeSince,
        DateTimeOffset newerSchemeSince,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Thrown when a slug addresses no group the site grades.
/// </summary>
public sealed class HostedGroupNotFoundException()
    : MathCompsException(
        "No graded group goes by this slug",
        RefusalKind.NotFound,
        LogLevel.Information);

/// <summary>
/// Thrown when a grade is changed for a student and a problem nobody grades, or one the student said nothing about
/// while their entry counted.
/// </summary>
public sealed class HostedGradeTargetException()
    : MathCompsException(
        "Nobody grades this student on this problem, or nothing they said about it counts",
        RefusalKind.NotFound,
        LogLevel.Error);

/// <summary>
/// Thrown when a change would take back a final grade: unsettle it, or take its mark back.
/// </summary>
public sealed class HostedGradeFinalException()
    : MathCompsException(
        "A final grade cannot be taken back",
        RefusalKind.Conflict,
        LogLevel.Information);

/// <summary>
/// Thrown when a grade is made final while its student can still comment on their solutions
/// (<see cref="HostedEntryRules.NotesCloseAt"/>).
/// </summary>
public sealed class HostedGradeNotesOpenException()
    : MathCompsException(
        "The student can still comment on their solutions",
        RefusalKind.Conflict,
        LogLevel.Information);

/// <summary>
/// Thrown when a grader claims a grade, or lets go of the claim on it, while another grader holds that claim.
/// </summary>
public sealed class HostedGradeClaimedException()
    : MathCompsException(
        "Another grader holds the claim on this grade",
        RefusalKind.Conflict,
        LogLevel.Information);

/// <summary>
/// Thrown when a grader claims a grade that is final, which nobody needs to claim any more.
/// </summary>
public sealed class HostedGradeClaimFinalException()
    : MathCompsException(
        "A final grade takes no claim",
        RefusalKind.Conflict,
        LogLevel.Information);

/// <summary>
/// Thrown when a change would leave a grade breaking the rules its fields state (<see cref="HostedGrade"/>).
/// </summary>
public sealed class HostedGradeValueException()
    : MathCompsException(
        "The grade is not valid",
        RefusalKind.Invalid,
        LogLevel.Information);
