namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// Something a grade proposal says a solution lacks.
/// </summary>
/// <param name="Text">What the solution lacks.</param>
/// <param name="Turns"><inheritdoc cref="GradeProposalPointDto" path="/param[@name='Turns']"/></param>
public record GradeProposalMissingDto(string Text, IReadOnlyList<GradeProposalTurnDto> Turns);
