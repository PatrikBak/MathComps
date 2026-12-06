using MathComps.Domain.Contracts.Selection;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Organizations;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Selection;

/// <summary>
/// Implements <see cref="IProposalService"/> over the database, each change one write through
/// <see cref="SelectionRules.RunWriteAsync"/>. The account's lead categories are read before the write waits its
/// turn, since no selection write changes them.
/// </summary>
/// <param name="dbContextFactory">Creates the context each change runs on.</param>
/// <param name="members">Reads which categories the account making a change leads.</param>
public sealed class ProposalService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IOrganizationMemberService members)
    : IProposalService
{
    /// <inheritdoc/>
    public Task SetAsideAsync(
        string organizationSlug, Guid userId, Guid proposalId, bool isSetAside,
        CancellationToken cancellationToken = default) =>
        // Set aside or back, as asked, by a lead
        RunLeadWriteAsync(organizationSlug, userId, proposalId, (_, proposal) =>
        {
            // The proposal's new standing
            proposal.IsSetAside = isSetAside;

            // Nothing more to write
            return Task.CompletedTask;
        }, cancellationToken);

    /// <inheritdoc/>
    public Task SetCategoryRecommendedAsync(
        string organizationSlug, Guid userId, Guid proposalId, string category, bool isRecommended,
        CancellationToken cancellationToken = default) =>
        // The recommendation switched by a lead
        RunLeadWriteAsync(organizationSlug, userId, proposalId, async (dbContext, proposal) =>
        {
            // The category, one of the proposal's organization's
            var categoryId = await dbContext.OrganizationCategories
                .Where(candidate => candidate.OrganizationId == proposal.OrganizationId && candidate.Name == category)
                .Select(candidate => (Guid?)candidate.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new SelectionTargetNotFoundException();

            // The recommendation as it stands, if the proposal has it
            var recommendation = await dbContext.ProposalRecommendations
                .FindAsync([proposalId, categoryId], cancellationToken);

            // A recommendation the proposal lacks, added
            if (isRecommended && recommendation is null)
                dbContext.ProposalRecommendations.Add(
                    new ProposalRecommendation { ProposalId = proposalId, CategoryId = categoryId });

            // A recommendation taken back, where the proposal has it
            if (!isRecommended && recommendation is not null)
                dbContext.ProposalRecommendations.Remove(recommendation);
        }, cancellationToken);

    /// <inheritdoc/>
    public Task SetPaperRecommendedAsync(
        string organizationSlug, Guid userId, Guid proposalId, Guid paperId, bool isRecommended,
        CancellationToken cancellationToken = default) =>
        // The recommendation switched by a lead
        RunLeadWriteAsync(organizationSlug, userId, proposalId, async (dbContext, proposal) =>
        {
            // Whether the paper is one with no category on a board of the proposal's organization
            var isPaperThere = await dbContext.SelectionPapers.AnyAsync(
                paper => paper.Id == paperId
                    && paper.CategoryId == null
                    && paper.Board.OrganizationId == proposal.OrganizationId,
                cancellationToken);

            // A paper the organization's boards don't hold, or one with a category, is no paper to recommend for
            if (!isPaperThere)
                throw new SelectionTargetNotFoundException();

            // The recommendation as it stands, if the proposal has it
            var recommendation = await dbContext.ProposalPaperRecommendations
                .FindAsync([proposalId, paperId], cancellationToken);

            // A recommendation the proposal lacks, added
            if (isRecommended && recommendation is null)
                dbContext.ProposalPaperRecommendations.Add(
                    new ProposalPaperRecommendation { ProposalId = proposalId, PaperId = paperId });

            // A recommendation taken back, where the proposal has it
            if (!isRecommended && recommendation is not null)
                dbContext.ProposalPaperRecommendations.Remove(recommendation);
        }, cancellationToken);

    /// <inheritdoc/>
    public async Task RateAsync(
        string organizationSlug,
        Guid proposalId,
        Guid raterId,
        decimal? beauty,
        IReadOnlyList<DifficultyScoreDto>? difficulties,
        decimal? difficulty,
        CancellationToken cancellationToken = default)
    {
        // The difficulties the rating lists, none when it lists no scales
        var listed = difficulties ?? [];

        // Every difficulty given, the one given on its own being a score on the scale naming no category
        var scores = difficulty is { } lone
            ? [.. listed, new DifficultyScoreDto(null, lone)]
            : listed;

        // Two difficulties on one scale leave the rating's score on it unclear
        if (scores.Select(score => score.Category).Distinct().Count() < scores.Count)
            throw new ProposalRatingRepeatedScaleException();

        // The rating, as one selection write
        await SelectionRules.RunWriteAsync(dbContextFactory, async dbContext =>
        {
            // A proposal gone from the selection, or another organization's, takes no rating
            var proposal = await SelectionRules.ReadProposalAsync(
                dbContext, organizationSlug, proposalId, cancellationToken);

            // How the proposal's organization rates beauty and difficulty
            var settings = await dbContext.Organizations
                .Where(organization => organization.Id == proposal.OrganizationId)
                .Select(organization => new
                {
                    organization.BeautyTop,
                    organization.RatesDifficultyPerCategory,
                    organization.DifficultyTop,
                })
                .SingleAsync(cancellationToken);

            // A rating listing no scales knows only the scale naming no category, which an organization rating per
            // category lacks
            if (difficulties is null && settings.RatesDifficultyPerCategory)
                throw new ProposalRatingScaleException();

            // A beauty off its scale or between its steps is no score the rating can hold
            if (beauty is { } givenBeauty && !IsOnScale(givenBeauty, settings.BeautyTop))
                throw new ProposalRatingValueException();

            // The organization's categories, each with its name
            var categories = await dbContext.OrganizationCategories
                .Where(category => category.OrganizationId == proposal.OrganizationId)
                .Select(category => new { category.Id, category.Name })
                .ToListAsync(cancellationToken);

            // Each difficulty given, by the category whose scale it is on, null for the scale naming none, refused
            // unless the organization rates that scale and the scale holds the score
            var given = scores
                .Select(score =>
                {
                    // The category named, which has to be one of the organization's
                    var categoryId = score.Category is { } name
                        ? categories.FirstOrDefault(category => category.Name == name)?.Id
                            ?? throw new ProposalRatingScaleException()
                        : (Guid?)null;

                    // A score names a category exactly when the organization rates one difficulty per category
                    if (categoryId.HasValue != settings.RatesDifficultyPerCategory)
                        throw new ProposalRatingScaleException();

                    // A score off its scale or between its steps is no score the rating can hold
                    if (!IsOnScale(score.Score, settings.DifficultyTop))
                        throw new ProposalRatingValueException();

                    // The score, by its category
                    return (CategoryId: categoryId, score.Score);
                })
                .ToList();

            // The rating the reviewer gave the proposal before, if any, with its difficulties
            var rating = await dbContext.ProposalRatings
                .Include(stored => stored.Difficulties)
                .FirstOrDefaultAsync(
                    stored => stored.ProposalId == proposalId && stored.UserId == raterId, cancellationToken);

            // No score at all takes the rating back
            if (beauty is null && scores.Count == 0)
            {
                // Gone with its difficulties, where there was one
                if (rating is not null)
                    dbContext.ProposalRatings.Remove(rating);

                // Nothing more to write
                return;
            }

            // A first rating starts as a row of its own
            if (rating is null)
            {
                // The row, carrying the organization's beauty top, its scores set below
                rating = new ProposalRating
                {
                    ProposalId = proposalId,
                    UserId = raterId,
                    OrganizationId = proposal.OrganizationId,
                    BeautyTop = settings.BeautyTop,
                };

                // Saved with the write
                dbContext.ProposalRatings.Add(rating);
            }

            // The beauty given now
            rating.Beauty = beauty;

            // The scores held on scales left out now, taken back
            foreach (var dropped in rating.Difficulties
                         .Where(stored => given.All(score => score.CategoryId != stored.CategoryId))
                         .ToList())
                rating.Difficulties.Remove(dropped);

            // Each difficulty given now, on its scale
            foreach (var (categoryId, score) in given)
            {
                // The score the rating held on that scale, if any
                var stored = rating.Difficulties.FirstOrDefault(held => held.CategoryId == categoryId);

                // A scale scored before takes the new score
                if (stored is not null)
                    stored.Score = score;

                // A scale scored for the first time takes a row of its own, carrying the organization's top
                else
                    rating.Difficulties.Add(new ProposalRatingDifficulty
                    {
                        ProposalId = proposalId,
                        UserId = raterId,
                        OrganizationId = proposal.OrganizationId,
                        CategoryId = categoryId,
                        DifficultyTop = settings.DifficultyTop,
                        Score = score,
                    });
            }
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task DeleteAsync(
        string organizationSlug, Guid userId, Guid proposalId, CancellationToken cancellationToken = default) =>
        // The delete, by a lead
        RunLeadWriteAsync(organizationSlug, userId, proposalId, async (dbContext, proposal) =>
        {
            // A problem a paper has taken stays in its round, so its proposal stays with it
            if (!SelectionRules.IsInPool(proposal.Problem.Round.Competition.Path))
                throw new SelectionProposalUsedException();

            // The proposal gone from the selection and its discussion closed, its problem and conversations kept
            proposal.DeletedAt = DateTimeOffset.UtcNow;

            // And the proposal off every board it stood on
            await SelectionRules.RemoveSlotsAsync(dbContext, [proposal.ProblemId], cancellationToken);
        }, cancellationToken);

    /// <summary>
    /// Runs a change to one proposal as one selection write. Only an account leading one of the organization's
    /// categories may make it, and any such account may, whatever the proposal is recommended for.
    /// </summary>
    /// <param name="organizationSlug">
    /// The <see cref="Organization.Slug"/> of the organization whose pool the proposal is in.
    /// </param>
    /// <param name="userId">The account making the change.</param>
    /// <param name="proposalId">The proposal.</param>
    /// <param name="change">
    /// The change, handed the context and the proposal; whatever it leaves tracked is saved.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the change has committed.</returns>
    /// <exception cref="ProposalNotLeadException">
    /// Thrown when the account leads none of the organization's categories.
    /// </exception>
    /// <exception cref="SelectionTargetNotFoundException">
    /// Thrown when no live proposal of the organization's pool has the id.
    /// </exception>
    private async Task RunLeadWriteAsync(
        string organizationSlug, Guid userId, Guid proposalId, Func<MathCompsDbContext, Proposal, Task> change,
        CancellationToken cancellationToken)
    {
        // Whether the account leads any of the organization's categories
        var isLead = (await members.GetLeadCategoryIdsAsync(userId, organizationSlug, cancellationToken)).Count > 0;

        // The change, as one selection write
        await SelectionRules.RunWriteAsync(dbContextFactory, async dbContext =>
        {
            // The proposal, so a missing one is refused before a non-lead account is
            var proposal = await SelectionRules.ReadProposalAsync(
                dbContext, organizationSlug, proposalId, cancellationToken);

            // Only a lead changes a proposal
            if (!isLead)
                throw new ProposalNotLeadException();

            // The change itself
            await change(dbContext, proposal);
        }, cancellationToken);
    }

    /// <summary>
    /// Says whether a score is one of a scale's steps.
    /// </summary>
    /// <param name="score">The score.</param>
    /// <param name="top">The highest score on the scale, which runs from <see cref="ProposalRating.MinScore"/>.</param>
    /// <returns>Whether the score is on the scale.</returns>
    private static bool IsOnScale(decimal score, int top) =>
        // Within the scale, landing on a step
        score >= ProposalRating.MinScore && score <= top && score * ProposalRating.StepsPerPoint % 1 == 0;
}
