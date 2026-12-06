using MathComps.Domain.Contracts.Selection;
using MathComps.Domain.EfCoreEntities;
using Microsoft.Extensions.Logging;

namespace MathComps.Infrastructure.Services.Selection;

/// <summary>
/// Changes what the reviewers record about the proposals. Only a lead of one of the organization's categories sets a
/// proposal aside, changes what it is recommended for or deletes it, whichever proposal it is. Every change runs after
/// every one before it has finished, so none of them acts on a state another is moving.
/// </summary>
public interface IProposalService
{
    /// <summary>
    /// Sets a proposal aside, or brings it back.
    /// </summary>
    /// <param name="organizationSlug">
    /// The <see cref="Organization.Slug"/> of the organization whose pool the proposal is in.
    /// </param>
    /// <param name="userId">
    /// The account making the change, which has to lead one of the organization's categories.
    /// </param>
    /// <param name="proposalId">The proposal.</param>
    /// <param name="isSetAside">Whether the proposal should be set aside.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the change is saved.</returns>
    /// <exception cref="ProposalNotLeadException">
    /// Thrown when the account leads none of the organization's categories.
    /// </exception>
    /// <exception cref="SelectionTargetNotFoundException">
    /// Thrown when no live proposal of the organization's pool has the id.
    /// </exception>
    Task SetAsideAsync(
        string organizationSlug, Guid userId, Guid proposalId, bool isSetAside,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recommends a proposal for one category, or takes the recommendation back, leaving the other categories as
    /// they stand.
    /// </summary>
    /// <param name="organizationSlug">
    /// The <see cref="Organization.Slug"/> of the organization whose pool the proposal is in.
    /// </param>
    /// <param name="userId">
    /// The account making the change, which has to lead one of the organization's categories.
    /// </param>
    /// <param name="proposalId">The proposal.</param>
    /// <param name="category">The category, by its <see cref="OrganizationCategory.Name"/>.</param>
    /// <param name="isRecommended">Whether the proposal should be recommended for <paramref name="category"/>.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the change is saved.</returns>
    /// <exception cref="ProposalNotLeadException">
    /// Thrown when the account leads none of the organization's categories.
    /// </exception>
    /// <exception cref="SelectionTargetNotFoundException">
    /// Thrown when no live proposal of the organization's pool has the id, or the organization lists no category of
    /// the name.
    /// </exception>
    Task SetCategoryRecommendedAsync(
        string organizationSlug, Guid userId, Guid proposalId, string category, bool isRecommended,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recommends a proposal for one paper with no category, which is its own category, or takes the recommendation
    /// back, leaving the other recommendations as they stand.
    /// </summary>
    /// <param name="organizationSlug">
    /// The <see cref="Organization.Slug"/> of the organization whose pool the proposal is in.
    /// </param>
    /// <param name="userId">
    /// The account making the change, which has to lead one of the organization's categories.
    /// </param>
    /// <param name="proposalId">The proposal.</param>
    /// <param name="paperId">The paper, one with no category on a board of the organization.</param>
    /// <param name="isRecommended">Whether the proposal should be recommended for <paramref name="paperId"/>.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the change is saved.</returns>
    /// <exception cref="ProposalNotLeadException">
    /// Thrown when the account leads none of the organization's categories.
    /// </exception>
    /// <exception cref="SelectionTargetNotFoundException">
    /// Thrown when no live proposal of the organization's pool has the id, or no paper with no category on the
    /// organization's boards has the paper id.
    /// </exception>
    Task SetPaperRecommendedAsync(
        string organizationSlug, Guid userId, Guid proposalId, Guid paperId, bool isRecommended,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets one reviewer's rating of a proposal to the scores given, replacing whatever they gave before, so a
    /// difficulty scale left out loses its score. Giving no score at all takes the rating back.
    /// </summary>
    /// <param name="organizationSlug">
    /// The <see cref="Organization.Slug"/> of the organization whose pool the proposal is in.
    /// </param>
    /// <param name="proposalId">The proposal.</param>
    /// <param name="raterId">The reviewer rating it.</param>
    /// <param name="beauty">
    /// How beautiful the reviewer finds it, from <see cref="ProposalRating.MinScore"/> to the organization's
    /// <see cref="Organization.BeautyTop"/> in tenths; null for no score.
    /// </param>
    /// <param name="difficulties">
    /// How difficult the reviewer finds it on each of the organization's difficulty scales they score, each from
    /// <see cref="ProposalRating.MinScore"/> to the organization's <see cref="Organization.DifficultyTop"/> in tenths.
    /// Null lists no scales, which only an organization rating one difficulty accepts.
    /// </param>
    /// <param name="difficulty">
    /// How difficult the reviewer finds it on the scale naming no category, given apart from
    /// <paramref name="difficulties"/>; null for no score there.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the change is saved.</returns>
    /// <exception cref="ProposalRatingValueException">
    /// Thrown when a score is off its scale or between its steps.
    /// </exception>
    /// <exception cref="ProposalRatingScaleException">
    /// Thrown when a difficulty is on a scale the organization does not rate, or the rating lists no scales where the
    /// organization rates one per category.
    /// </exception>
    /// <exception cref="ProposalRatingRepeatedScaleException">
    /// Thrown when two difficulties are on one scale.
    /// </exception>
    /// <exception cref="SelectionTargetNotFoundException">
    /// Thrown when no live proposal of the organization's pool has the id.
    /// </exception>
    Task RateAsync(
        string organizationSlug,
        Guid proposalId,
        Guid raterId,
        decimal? beauty,
        IReadOnlyList<DifficultyScoreDto>? difficulties,
        decimal? difficulty,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a proposal from the selection, emptying every slot it stands in. Its problem and conversations stay
    /// where they are, and the reviewers' discussion of it closes with it.
    /// </summary>
    /// <param name="organizationSlug">
    /// The <see cref="Organization.Slug"/> of the organization whose pool the proposal is in.
    /// </param>
    /// <param name="userId">
    /// The account making the change, which has to lead one of the organization's categories.
    /// </param>
    /// <param name="proposalId">The proposal.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the deletion is saved.</returns>
    /// <exception cref="ProposalNotLeadException">
    /// Thrown when the account leads none of the organization's categories.
    /// </exception>
    /// <exception cref="SelectionTargetNotFoundException">
    /// Thrown when no live proposal of the organization's pool has the id.
    /// </exception>
    /// <exception cref="SelectionProposalUsedException">Thrown when a paper has taken it.</exception>
    Task DeleteAsync(
        string organizationSlug, Guid userId, Guid proposalId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Thrown when an id or a category's name names nothing the selection holds.
/// </summary>
public sealed class SelectionTargetNotFoundException()
    : MathCompsException(
        "Nothing in the selection answers to that id or name",
        RefusalKind.NotFound,
        LogLevel.Information);

/// <summary>
/// Thrown when a write would take or delete a problem a paper has already taken, which only the board holding it
/// may move.
/// </summary>
public sealed class SelectionProposalUsedException()
    : MathCompsException(
        "A paper has already taken this problem",
        RefusalKind.Conflict,
        LogLevel.Information);

/// <summary>
/// Thrown when a proposal is set aside, has what it is recommended for changed or is deleted by an account leading
/// none of its organization's categories.
/// </summary>
public sealed class ProposalNotLeadException()
    : MathCompsException(
        "Only the leads of the organization's categories make this change",
        RefusalKind.Forbidden,
        LogLevel.Error);

/// <summary>
/// Thrown when a rating would hold a score off its scale or between its steps.
/// </summary>
public sealed class ProposalRatingValueException()
    : MathCompsException(
        "The rating is not valid",
        RefusalKind.Invalid,
        LogLevel.Error);

/// <summary>
/// Thrown when a rating would score a difficulty on a scale its proposal's organization does not rate, or would list
/// no scales where the organization rates one per category. The scales it does not rate are a category it does not
/// list, any category where it rates one difficulty, and the scale naming no category where it rates one per
/// category. A client that read the selection before the organization changed how it rates sends one.
/// </summary>
public sealed class ProposalRatingScaleException()
    : MathCompsException(
        "The organization rates no such difficulty",
        RefusalKind.Invalid,
        LogLevel.Information);

/// <summary>
/// Thrown when a rating would score one difficulty scale twice.
/// </summary>
public sealed class ProposalRatingRepeatedScaleException()
    : MathCompsException(
        "The rating scores one difficulty twice",
        RefusalKind.Invalid,
        LogLevel.Error);
