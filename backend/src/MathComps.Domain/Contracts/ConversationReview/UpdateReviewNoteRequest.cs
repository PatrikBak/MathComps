using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.ConversationReview;

/// <summary>
/// A request to revise a note. It replaces what the note says rather than adding to it, so both fields stand for
/// the note's whole new state and clearing the category means passing null.
/// </summary>
/// <param name="Content">What the note should now say (markdown), null when the request sent null.</param>
/// <param name="Category">Praise, or the failure it should now name, or null to name neither.</param>
public record UpdateReviewNoteRequest(string? Content, DefenseReportCategory? Category);
