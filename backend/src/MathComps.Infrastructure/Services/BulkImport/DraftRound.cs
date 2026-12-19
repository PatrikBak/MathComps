using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.BulkImport;

/// <summary>
/// What a draft says about the round its problems land in.
/// </summary>
/// <param name="Date"><inheritdoc cref="Round.Date" path="/summary"/></param>
/// <param name="VisibleSince"><inheritdoc cref="Round.VisibleSince" path="/summary"/></param>
/// <param name="SolutionsVisibleSince"><inheritdoc cref="Round.SolutionsVisibleSince" path="/summary"/></param>
public record DraftRound(
    DateOnly Date,
    DateTimeOffset? VisibleSince,
    DateTimeOffset? SolutionsVisibleSince);
