namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// A request to count one change of a problem's marking scheme as seen by the grader sending it.
/// </summary>
/// <param name="SchemeSince">
/// When the scheme the change starts from took its text, null when the request sent none.
/// </param>
/// <param name="NewerSchemeSince">
/// When the scheme the change leads to took its text, null when the request sent none.
/// </param>
public record MarkGradeSchemeSeenRequest(DateTimeOffset? SchemeSince, DateTimeOffset? NewerSchemeSince);
