using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Selection;

/// <summary>
/// A request to set the caller's whole rating of a proposal. Giving no score at all takes the rating back.
/// </summary>
/// <param name="Beauty"><inheritdoc cref="ProposalRating.Beauty" path="/summary"/></param>
/// <param name="Difficulty">
/// How difficult the caller finds the proposal on the scale naming no category, given apart from
/// <paramref name="Difficulties"/>; null for no score there.
/// </param>
/// <param name="Difficulties">
/// How difficult the caller finds the proposal on each scale they score; a scale left out keeps no score. Null lists
/// no scales, which only an organization rating one difficulty accepts.
/// </param>
public record SetRatingRequest(
    decimal? Beauty,
    decimal? Difficulty = null,
    IReadOnlyList<DifficultyScoreDto>? Difficulties = null);
