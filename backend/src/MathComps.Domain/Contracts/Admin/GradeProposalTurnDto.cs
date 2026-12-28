namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// Where one message a grade proposal points at sits among the student's conversations.
/// </summary>
/// <param name="ConversationId">The conversation the message is in.</param>
/// <param name="TurnId">The message.</param>
/// <param name="Sequence"><inheritdoc cref="EfCoreEntities.DefenseTurn.Sequence" path="/summary"/></param>
public record GradeProposalTurnDto(Guid ConversationId, Guid TurnId, int Sequence);
