using System.ComponentModel.DataAnnotations;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// How difficult one reviewer finds a proposal on one of its organization's difficulty scales: the scale of one of
/// its categories, or the one scale naming no category, whichever way the organization rates.
/// </summary>
/// <remarks>
/// The database holds the row to the scales its organization rates. The row names a category exactly when the
/// organization's <see cref="Organization.RatesDifficultyPerCategory"/> is set. It also carries the organization's
/// <see cref="Organization.DifficultyTop"/>, kept in step with the organization, which caps its score.
/// </remarks>
public class ProposalRatingDifficulty
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// FK to the proposal rated, together with <see cref="UserId"/> the rating the score belongs to.
    /// </summary>
    public required Guid ProposalId { get; set; }

    /// <summary>
    /// FK to the reviewer who gave the score, together with <see cref="ProposalId"/> the rating it belongs to.
    /// </summary>
    public required Guid UserId { get; set; }

    /// <summary>
    /// FK to the organization whose pool the proposal is in.
    /// </summary>
    public required Guid OrganizationId { get; set; }

    /// <summary>
    /// FK to the category whose scale the score is on, one of the organization's; null for the scale naming no
    /// category.
    /// </summary>
    public Guid? CategoryId { get; set; }

    /// <summary>
    /// Navigation to the category; null for the scale naming no category.
    /// </summary>
    public OrganizationCategory? Category { get; set; }

    /// <summary>
    /// The organization's <see cref="Organization.DifficultyTop"/>, the highest score the row can hold.
    /// </summary>
    [Range(ProposalRating.MinScore + 1, Organization.MaxTop)]
    public required int DifficultyTop { get; set; }

    /// <summary>
    /// How difficult the reviewer finds the problem on the scale, from <see cref="ProposalRating.MinScore"/> to
    /// <see cref="DifficultyTop"/> in tenths.
    /// </summary>
    [Range(ProposalRating.MinScore, Organization.MaxTop)]
    public required decimal Score { get; set; }
}
