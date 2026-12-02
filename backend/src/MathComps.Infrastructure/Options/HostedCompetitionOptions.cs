namespace MathComps.Infrastructure.Options;

/// <summary>
/// Options for the competitions the site hosts itself.
/// </summary>
public class HostedCompetitionOptions
{
    /// <summary>
    /// The name of the configuration section for hosted competition options.
    /// </summary>
    public const string ConfigurationSectionName = "HostedCompetitions";

    /// <summary>
    /// The longest what a student says about their own solution may be, in characters.
    /// </summary>
    public required int MaxNoteChars { get; set; }
}
