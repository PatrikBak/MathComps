using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// A message of one of a student's conversations about a problem.
/// </summary>
/// <param name="Conversation">
/// The conversation's place among the student's conversations about the problem, 1 for the oldest.
/// </param>
/// <param name="Message">The message's <see cref="DefenseTurn.Sequence"/>.</param>
public record MessageReference(int Conversation, int Message);
