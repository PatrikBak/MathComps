namespace MathComps.Infrastructure.Services.Defense.Engine;

/// <summary>
/// Thrown when an examiner note fails a check it has to pass before a turn may run under it.
/// </summary>
/// <param name="message">What is wrong with the note, naming its file.</param>
public abstract class ExaminerNoteException(string message) : Exception(message);

/// <summary>
/// Thrown when a note, or one of its sections, holds nothing but whitespace.
/// </summary>
/// <param name="description">What the refusal calls the note.</param>
public sealed class ExaminerNoteEmptyException(string description)
    : ExaminerNoteException($"{description} is empty.");

/// <summary>
/// Thrown when a note carries a placeholder the engine never fills.
/// </summary>
/// <param name="description">What the refusal calls the note.</param>
/// <param name="token">The placeholder's name.</param>
public sealed class ExaminerNoteUnfilledPlaceholderException(string description, string token)
    : ExaminerNoteException($"{description} carries a '{{{token}}}' placeholder that nothing fills.");

/// <summary>
/// Thrown when a note lacks a placeholder the engine fills, so the value meant for it would be dropped.
/// </summary>
/// <param name="description">What the refusal calls the note.</param>
/// <param name="token">The placeholder's name.</param>
public sealed class ExaminerNoteMissingPlaceholderException(string description, string token)
    : ExaminerNoteException($"{description} has no '{{{token}}}' placeholder.");

/// <summary>
/// Thrown when a note split into named sections lacks a section the engine reads.
/// </summary>
/// <param name="path">The note's path.</param>
/// <param name="section">The section's name.</param>
public sealed class ExaminerNoteMissingSectionException(string path, string section)
    : ExaminerNoteException($"The examiner note at '{path}' has no [{section}] section.");

/// <summary>
/// Thrown when a note split into named sections holds a section the engine never reads.
/// </summary>
/// <param name="path">The note's path.</param>
/// <param name="section">The section's name.</param>
public sealed class ExaminerNoteUnreadSectionException(string path, string section)
    : ExaminerNoteException($"The examiner note at '{path}' has a [{section}] section nothing reads.");

/// <summary>
/// Thrown when a note split into named sections has text above its first section, which belongs to no section.
/// </summary>
/// <param name="description">What the refusal calls the note.</param>
public sealed class ExaminerNoteTextAboveFirstSectionException(string description)
    : ExaminerNoteException($"{description} has text above its first section.");

/// <summary>
/// Thrown when a note split into named sections opens more than one section under the same name.
/// </summary>
/// <param name="description">What the refusal calls the note.</param>
/// <param name="section">The section's name.</param>
public sealed class ExaminerNoteRepeatedSectionException(string description, string section)
    : ExaminerNoteException($"{description} has more than one [{section}] section.");
