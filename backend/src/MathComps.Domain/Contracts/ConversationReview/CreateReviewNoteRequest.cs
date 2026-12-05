using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.ConversationReview;

/// <summary>
/// A request to write a note about a defense conversation.
/// </summary>
/// <param name="SessionId">The conversation to write about, null when the request sent null.</param>
/// <param name="TurnId">
/// The reply to write against, or null to write against the conversation as a whole. It has to be one of that
/// conversation's own replies.
/// </param>
/// <param name="Content">The note itself (markdown), null when the request sent null.</param>
/// <param name="Category">Praise, or the failure it names, or null to name neither.</param>
public record CreateReviewNoteRequest(
    Guid? SessionId, Guid? TurnId, string? Content, DefenseReportCategory? Category);
