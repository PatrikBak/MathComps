namespace MathComps.Infrastructure.Options;

/// <summary>
/// Options for the window after a hosted entry ends in which its student may still comment on their own solutions.
/// </summary>
public class HostedNoteWindowOptions
{
    /// <summary>
    /// The name of the configuration section for the note window's options.
    /// </summary>
    public const string ConfigurationSectionName = "HostedNoteWindow";

    /// <summary>
    /// How long after an entry ends a student may still say something about their own solutions, in minutes.
    /// </summary>
    /// <remarks>
    /// Zero closes the window with the entry.
    ///
    /// The copy telling students how long they have names this in words rather than reading it, so moving it
    /// means moving <c>selfAssessmentNote</c> and <c>selfAssessmentPracticeNote</c> in all three locales too.
    /// </remarks>
    public required int GraceMinutes { get; set; }
}
