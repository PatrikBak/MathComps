using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Selection;

/// <summary>
/// A request to set the caller's whole rating of a proposal. Giving no score at all takes the rating back.
/// </summary>
/// <param name="Beauty"><inheritdoc cref="ProposalRating.Beauty" path="/summary"/></param>
/// <param name="Difficulties">
/// How difficult the caller finds the proposal on each scale they score; a scale left out keeps no score.
/// </param>
public record SetRatingRequest(decimal? Beauty, IReadOnlyList<DifficultyScoreDto> Difficulties);
