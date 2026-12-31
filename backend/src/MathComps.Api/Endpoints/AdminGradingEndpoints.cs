using MathComps.Api.Constants;
using MathComps.Domain.Contracts.Admin;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Users;

namespace MathComps.Api.Endpoints;

/// <summary>
/// Maps the endpoints for grading the hosted groups, gated by the <see cref="AuthorizationPolicies.Admin"/>
/// policy.
/// </summary>
public static class AdminGradingEndpoints
{
    /// <summary>
    /// The base path the grading endpoints hang off.
    /// </summary>
    private const string GradingPath = "/admin/grading";

    /// <summary>
    /// Maps the <c>/admin/grading</c> endpoints onto the route builder.
    /// </summary>
    /// <param name="app">The route builder to register the endpoints on.</param>
    public static void MapAdminGradingEndpoints(this IEndpointRouteBuilder app)
    {
        // Read everything grading one group starts from
        app.MapGet($"{GradingPath}/groups/{{slug}}", async (
            string slug,
            HttpContext context,
            IUserManager userManager,
            IAdminGradingService gradingService,
            CancellationToken cancellationToken) =>
        {
            // The grader reading the board, whose own claims the board marks
            var readerId = await userManager.RequireUserIdAsync(context);

            // The board
            var board = await gradingService.GetBoardAsync(readerId, slug, cancellationToken);

            // Return it
            return Results.Ok(board);
        })
        .RequireAuthorization(AuthorizationPolicies.Admin)
        .RequireRateLimiting(RateLimiterPolicies.ApiRateLimit);

        // Change one student's grade on one problem
        app.MapPatch($"{GradingPath}/problems/{{problemId:guid}}/students/{{userId:guid}}", async (
            Guid problemId,
            Guid userId,
            UpdateGradeRequest request,
            HttpContext context,
            IUserManager userManager,
            IAdminGradingService gradingService,
            CancellationToken cancellationToken) =>
        {
            // A change carrying nothing names nothing to change, so it is refused
            if (request is { Mark: null, Help: null, InternalComment: null, IsFinal: null })
                throw new BadHttpRequestException("A grade change must carry something to change.");

            // The grader making it, taken from the caller rather than from what they sent
            var graderId = await userManager.RequireUserIdAsync(context);

            // Apply the change
            var standing = await gradingService.UpdateGradeAsync(
                graderId, problemId, userId, request, cancellationToken);

            // Return where the grade now stands
            return Results.Ok(standing);
        })
        .RequireAuthorization(AuthorizationPolicies.Admin)
        .RequireRateLimiting(RateLimiterPolicies.ApiRateLimit);

        // Make several students' grades on one problem final at once
        app.MapPost($"{GradingPath}/problems/{{problemId:guid}}/final", async (
            Guid problemId,
            FinalizeGradesRequest request,
            HttpContext context,
            IUserManager userManager,
            IAdminGradingService gradingService,
            CancellationToken cancellationToken) =>
        {
            // A body naming no students names no grade to make final
            if (request.UserIds is not { Count: > 0 } userIds)
                throw new BadHttpRequestException("Making grades final must name the students.");

            // The grader making them final, taken from the caller rather than from what they sent
            var graderId = await userManager.RequireUserIdAsync(context);

            // Make them final
            var grades = await gradingService.FinalizeGradesAsync(graderId, problemId, userIds, cancellationToken);

            // Return where they now stand
            return Results.Ok(grades);
        })
        .RequireAuthorization(AuthorizationPolicies.Admin)
        .RequireRateLimiting(RateLimiterPolicies.ApiRateLimit);

        // Claim one student's grade on one problem, so the other graders see the answer is taken
        app.MapPut($"{GradingPath}/problems/{{problemId:guid}}/students/{{userId:guid}}/claim", async (
            Guid problemId,
            Guid userId,
            HttpContext context,
            IUserManager userManager,
            IAdminGradingService gradingService,
            CancellationToken cancellationToken) =>
        {
            // The grader claiming it, taken from the caller rather than from what they sent
            var graderId = await userManager.RequireUserIdAsync(context);

            // Claim the grade
            await gradingService.ClaimAsync(graderId, problemId, userId, cancellationToken);

            // Nothing to return
            return Results.NoContent();
        })
        .RequireAuthorization(AuthorizationPolicies.Admin)
        .RequireRateLimiting(RateLimiterPolicies.ApiRateLimit);

        // Let go of the claim on one student's grade on one problem
        app.MapDelete($"{GradingPath}/problems/{{problemId:guid}}/students/{{userId:guid}}/claim", async (
            Guid problemId,
            Guid userId,
            HttpContext context,
            IUserManager userManager,
            IAdminGradingService gradingService,
            CancellationToken cancellationToken) =>
        {
            // The grader letting go, taken from the caller rather than from what they sent
            var graderId = await userManager.RequireUserIdAsync(context);

            // Let go of the claim
            await gradingService.ReleaseAsync(graderId, problemId, userId, cancellationToken);

            // Nothing to return
            return Results.NoContent();
        })
        .RequireAuthorization(AuthorizationPolicies.Admin)
        .RequireRateLimiting(RateLimiterPolicies.ApiRateLimit);

        // Count one change of a problem's marking scheme as seen by the grader
        app.MapPut($"{GradingPath}/problems/{{problemId:guid}}/scheme-seen", async (
            Guid problemId,
            MarkGradeSchemeSeenRequest request,
            HttpContext context,
            IUserManager userManager,
            IAdminGradingService gradingService,
            CancellationToken cancellationToken) =>
        {
            // A change is named by both its schemes, so a body missing either is refused
            if (request is not { SchemeSince: { } schemeSince, NewerSchemeSince: { } newerSchemeSince })
                throw new BadHttpRequestException("A seen change must name both its schemes.");

            // The grader who saw it, taken from the caller rather than from what they sent
            var graderId = await userManager.RequireUserIdAsync(context);

            // Count it as seen
            await gradingService.MarkSchemeSeenAsync(
                graderId, problemId, schemeSince, newerSchemeSince, cancellationToken);

            // Nothing to return
            return Results.NoContent();
        })
        .RequireAuthorization(AuthorizationPolicies.Admin)
        .RequireRateLimiting(RateLimiterPolicies.ApiRateLimit);
    }
}
