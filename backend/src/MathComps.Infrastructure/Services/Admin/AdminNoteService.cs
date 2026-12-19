using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.Contracts.ConversationReview;
using MathComps.Domain.Contracts.Helpers;
using MathComps.Domain.Contracts.Users;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Pagination;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Defense;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Organizations;
using MathComps.Infrastructure.Services.Selection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// Implements <see cref="IAdminNoteService"/> over the database.
/// </summary>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="localization">The source of the taxonomy that names the competitions.</param>
/// <param name="members">Reads the organizations a reviewer is a member of.</param>
/// <param name="paginationOptions">The bounds a page of the feed is cut by.</param>
public class AdminNoteService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IMetadataLocalizationService localization,
    IOrganizationMemberService members,
    IOptions<PaginationOptions> paginationOptions) : IAdminNoteService
{
    /// <inheritdoc/>
    public async Task<PagedList<AdminNoteFeedItemDto>> GetFeedAsync(
        Guid reviewerId,
        bool openOnly,
        int pageNumber,
        Language language,
        CancellationToken cancellationToken = default)
    {
        // The page as it will be served, which is how much of the feed one request can ask for.
        var bounds = PageBounds.ForServerPage(paginationOptions.Value, pageNumber);

        // This read's own context, since reading the feed is a unit of work in itself.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The organizations the reviewer is a member of.
        var organizationIds = await members.GetOrganizationIdsAsync(reviewerId, cancellationToken);

        // The conversations the reviewer reads, short of the ones belonging to an organization they are no member of.
        var reachableSessions = dbContext.DefenseSessions.WhereReachableByAdmin(dbContext, organizationIds);

        // Every note on a conversation the reviewer reads, save the ones whose conversation has lost its problem:
        // the queue and the conversation itself both require one, so surfacing it here would offer a way into a
        // conversation that can't be opened.
        var notes = dbContext.AdminNotes
            .AsNoTracking()
            .Where(note =>
                note.Session.EnvironmentTarget != null || note.Session.ProblemTarget != null)
            .Where(note => reachableSessions.Any(session => session.Id == note.SessionId));

        // Leave out what has already been settled, and what holds nothing to fix.
        if (openOnly)
        {
            // The categories that leave something to fix.
            var failures = DefenseReportCategory.Failures;

            // Keep the notes still standing: unsettled, and naming a failure or nothing at all.
            notes = notes.Where(note =>
                note.ResolvedAt == null && (note.Category == null || failures.Contains(note.Category.Value)));
        }

        // How many there are in all, for the pager.
        var totalCount = await notes.CountAsync(cancellationToken);

        // The page itself, newest first, each note carrying where it was written.
        var rows = await notes
            .OrderByDescending(note => note.CreatedAt)
            // A tie goes to the note written later: ids are time-ordered v7 Guids.
            .ThenByDescending(note => note.Id)
            .Skip(bounds.Skip)
            .Take(bounds.PageSize)
            .Select(note => new FeedRow(
                new ReviewNoteDto(
                    note.Id,
                    note.SessionId,
                    note.TurnId,
                    new UserIdentityDto(
                        note.Author.Id,
                        note.Author.IsDeleted ? null : note.Author.Username,
                        note.Author.Email),
                    note.AuthorId == reviewerId,
                    note.Content,
                    note.Category,
                    note.ResolvedAt,
                    note.CreatedAt,
                    note.UpdatedAt),
                new NamedDefenseTargets.Columns(
                    note.Session.EnvironmentTarget!.HandoutEnvironment.Handout.ContentId,
                    note.Session.EnvironmentTarget!.HandoutEnvironment.ContentId,
                    note.Session.ProblemTarget!.ProblemId,
                    note.Session.ProblemTarget!.Problem.Slug,
                    note.Session.ProblemTarget!.Problem.Number,
                    note.Session.ProblemTarget!.Problem.Round.Competition.Path,
                    note.Session.ProblemTarget!.Problem.Round.Season.EditionNumber,
                    note.Session.ProblemTarget!.Problem.Round.Season.StartYear,
                    note.Session.ProblemTarget!.Problem.Round.HostedGroupId),
                new UserIdentityDto(
                    note.Session.User.Id,
                    note.Session.User.IsDeleted ? null : note.Session.User.Username,
                    note.Session.User.Email),
                // Where a turn-level note hangs.
                note.Turn == null ? null : note.Turn.Sequence))
            .ToListAsync(cancellationToken);

        // The taxonomy as it stands, which names the competitions the problems come from.
        var registry = await localization.ReadRegistryAsync(cancellationToken);

        // The proposals among the page's problems.
        var proposals = await NamedDefenseTargets.LoadProposalsAsync(
            dbContext, rows.Select(row => row.Target), cancellationToken);

        // Each note with its conversation's problem named.
        var items = rows
            .Select(row => new AdminNoteFeedItemDto(
                row.Note,
                NamedDefenseTargets.Build(registry, language, row.Target, proposals),
                row.User,
                row.TurnSequence))
            .ToList();

        // Hand back the page.
        return new PagedList<AdminNoteFeedItemDto>(
            [.. items], bounds.PageNumber, bounds.PageSize, totalCount);
    }

    /// <summary>
    /// One note as the page comes back, its conversation's problem still as the columns naming it.
    /// </summary>
    /// <param name="Note"><inheritdoc cref="ReviewNoteDto" path="/summary"/></param>
    /// <param name="Target"><inheritdoc cref="NamedDefenseTargets.Columns" path="/summary"/></param>
    /// <param name="User"><inheritdoc cref="AdminNoteFeedItemDto.User" path="/summary"/></param>
    /// <param name="TurnSequence"><inheritdoc cref="AdminNoteFeedItemDto.TurnSequence" path="/summary"/></param>
    private sealed record FeedRow(
        ReviewNoteDto Note,
        NamedDefenseTargets.Columns Target,
        UserIdentityDto User,
        int? TurnSequence);
}
