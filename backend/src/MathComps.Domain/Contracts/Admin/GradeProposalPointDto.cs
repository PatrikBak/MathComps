namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// Points a grade proposal suggests for something a solution holds.
/// </summary>
/// <param name="Points">What it is worth.</param>
/// <param name="Text">What the solution holds.</param>
/// <param name="Turns">The messages it rests on, earlier conversations first, each in its own order.</param>
public record GradeProposalPointDto(int Points, string Text, IReadOnlyList<GradeProposalTurnDto> Turns);
