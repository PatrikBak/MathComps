using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// One turn of a defense conversation, as returned to the client.
/// </summary>
/// <param name="Id">The turn's identifier.</param>
/// <param name="Role">Who authored the turn.</param>
/// <param name="Content">The turn's text (markdown).</param>
/// <param name="CreatedAt">When the turn was recorded.</param>
/// <param name="Photos">The turn's <see cref="DefenseTurn.Photos"/>, in page order.</param>
/// <param name="IsHintClick"><inheritdoc cref="DefenseTurn.IsHintClick" path="/summary"/></param>
public record DefenseTurnDto(
    Guid Id,
    TranscriptRole Role,
    string Content,
    DateTimeOffset CreatedAt,
    IReadOnlyList<DefenseTurnPhotoDto> Photos,
    bool IsHintClick);
