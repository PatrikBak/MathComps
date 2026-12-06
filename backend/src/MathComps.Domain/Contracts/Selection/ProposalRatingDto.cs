using MathComps.Domain.Contracts.Users;
using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Selection;

/// <summary>
/// One reviewer's rating of a proposal.
/// </summary>
/// <param name="Rater">The reviewer who gave it.</param>
/// <param name="IsOwn">Whether the reviewer this was read for is the one who gave it.</param>
/// <param name="Beauty"><inheritdoc cref="ProposalRating.Beauty" path="/summary"/></param>
/// <param name="Difficulties">
/// How difficult the reviewer finds the proposal on each scale they scored, in the order the organization's
/// categories run.
/// </param>
public record ProposalRatingDto(
    UserIdentityDto Rater,
    bool IsOwn,
    decimal? Beauty,
    IReadOnlyList<DifficultyScoreDto> Difficulties);
