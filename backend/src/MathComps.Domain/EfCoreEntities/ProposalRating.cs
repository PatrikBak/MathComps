using System.ComponentModel.DataAnnotations;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One reviewer's rating of a proposal: how beautiful they find it, and how difficult on each difficulty scale its
/// organization rates. Every score runs from <see cref="MinScore"/> to its organization's top for it, in tenths. A
/// reviewer holds at most one per proposal.
/// </summary>
/// <remarks>
/// Any score can be left out, but not all of them, since a rating with none says nothing. The row carries its
/// organization's <see cref="Organization.BeautyTop"/>, which the database keeps in step with the organization, so
/// the row's own check holds its beauty to it.
/// </remarks>
public class ProposalRating
{
    /// <summary>
    /// The lowest score on every scale.
    /// </summary>
    public const int MinScore = 1;

    /// <summary>
    /// How many steps a scale takes from one whole score to the next, so a score times this is whole.
    /// </summary>
    public const int StepsPerPoint = 10;

    /// <summary>
    /// FK to the proposal rated.
    /// </summary>
    public required Guid ProposalId { get; set; }

    /// <summary>
    /// Navigation to the proposal.
    /// </summary>
    public Proposal Proposal { get; set; } = null!;

    /// <summary>
    /// FK to the reviewer who rated it.
    /// </summary>
    public required Guid UserId { get; set; }

    /// <summary>
    /// Navigation to the reviewer.
    /// </summary>
    public User User { get; set; } = null!;

    /// <summary>
    /// FK to the organization whose pool the proposal is in.
    /// </summary>
    public required Guid OrganizationId { get; set; }

    /// <summary>
    /// The organization's <see cref="Organization.BeautyTop"/>, the highest beauty the row can hold.
    /// </summary>
    [Range(MinScore + 1, Organization.MaxTop)]
    public required int BeautyTop { get; set; }

    /// <summary>
    /// How beautiful the reviewer finds the problem, from <see cref="MinScore"/> to <see cref="BeautyTop"/> in tenths;
    /// null while they have not said.
    /// </summary>
    [Range(MinScore, Organization.MaxTop)]
    public decimal? Beauty { get; set; }

    /// <summary>
    /// How difficult the reviewer finds the problem, one score per scale they have said it for.
    /// </summary>
    public ICollection<ProposalRatingDifficulty> Difficulties { get; } = [];
}
