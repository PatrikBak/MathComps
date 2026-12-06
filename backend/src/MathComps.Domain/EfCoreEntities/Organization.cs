using System.ComponentModel.DataAnnotations;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// A group of people picking problems together: its own categories, proposals and boards, and the email addresses
/// of its members.
/// </summary>
public class Organization
{
    /// <summary>
    /// The <see cref="Slug"/> of the organization preparing the competitions the site hosts. Its members pick their
    /// problems, and walk into them ahead of everybody else to try them.
    /// </summary>
    public const string MathCompsSlug = "mathcomps";

    /// <summary>
    /// The highest <see cref="BeautyTop"/> or <see cref="DifficultyTop"/> an organization can set, since a score keeps
    /// one digit before the point.
    /// </summary>
    public const int MaxTop = 9;

    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// URL-safe unique slug (lowercase, hyphenated) identifying the organization.
    /// </summary>
    [MaxLength(100)]
    public required string Slug { get; set; }

    /// <summary>
    /// What its members call it, the same in every language the site is read in.
    /// </summary>
    [MaxLength(100)]
    public required string Name { get; set; }

    /// <summary>
    /// Whether its problems need a statement and a solution in every language the site is read in, as a hosted round
    /// does; where false, any one text will do.
    /// </summary>
    public required bool NeedsEveryLanguage { get; set; }

    /// <summary>
    /// The highest beauty its reviewers give, on a scale running from <see cref="ProposalRating.MinScore"/>.
    /// </summary>
    [Range(ProposalRating.MinScore + 1, MaxTop)]
    public required int BeautyTop { get; set; }

    /// <summary>
    /// Whether its reviewers rate a proposal's difficulty once for each of its categories; where false, they rate one
    /// difficulty that names no category.
    /// </summary>
    public required bool RatesDifficultyPerCategory { get; set; }

    /// <summary>
    /// The highest difficulty its reviewers give, on every difficulty scale it rates. Each scale runs from
    /// <see cref="ProposalRating.MinScore"/>.
    /// </summary>
    [Range(ProposalRating.MinScore + 1, MaxTop)]
    public required int DifficultyTop { get; set; }

    /// <summary>
    /// The addresses on its list.
    /// </summary>
    public ICollection<OrganizationMember> Members { get; } = [];

    /// <summary>
    /// The categories it picks problems for.
    /// </summary>
    public ICollection<OrganizationCategory> Categories { get; } = [];
}
