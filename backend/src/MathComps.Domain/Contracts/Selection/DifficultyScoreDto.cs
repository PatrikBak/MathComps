using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Selection;

/// <summary>
/// How difficult a reviewer finds a proposal on one of its organization's difficulty scales.
/// </summary>
/// <param name="Category">
/// The <see cref="OrganizationCategory.Name"/> of the category whose scale the score is on; null for the one scale
/// naming no category.
/// </param>
/// <param name="Score"><inheritdoc cref="ProposalRatingDifficulty.Score" path="/summary"/></param>
public record DifficultyScoreDto(string? Category, decimal Score);
