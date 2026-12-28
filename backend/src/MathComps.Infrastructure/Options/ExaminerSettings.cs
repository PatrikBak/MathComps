using System.ComponentModel.DataAnnotations;

namespace MathComps.Infrastructure.Options;

/// <summary>
/// Settings for the examiner loop: the model configuration for each of its steps, the notes its prompts are filled
/// with, plus the revision cap. The annotations make a missing <c>Examiner</c> section fail validation.
/// </summary>
public class ExaminerSettings
{
    /// <summary>
    /// Configuration section name used in appsettings.json for these settings.
    /// </summary>
    public const string SectionName = "Examiner";

    /// <summary>
    /// The generate step: writes the examiner's next reply to the candidate.
    /// </summary>
    [Required]
    public required ChatStepSettings Generate { get; set; }

    /// <summary>
    /// The math-check step: finds the claims the reply makes and verifies each against the reference.
    /// </summary>
    [Required]
    public required ChatStepSettings MathCheck { get; set; }

    /// <summary>
    /// The leak-check step: scans the reply, in the context of the whole transcript, for over-explaining.
    /// </summary>
    [Required]
    public required ChatStepSettings LeakCheck { get; set; }

    /// <summary>
    /// The language-check step: reads the reply against the candidate's latest turn alone and says whether it drifted
    /// out of their language, and whether it assumes their gender.
    /// </summary>
    [Required]
    public required ChatStepSettings LanguageCheck { get; set; }

    /// <summary>
    /// Every chat step this class holds, by its path in the configuration.
    /// </summary>
    public IReadOnlyDictionary<string, ChatStepSettings> ChatSteps =>
        // Each step under the path it binds from
        new Dictionary<string, ChatStepSettings>
        {
            [$"{SectionName}:{nameof(Generate)}"] = Generate,
            [$"{SectionName}:{nameof(MathCheck)}"] = MathCheck,
            [$"{SectionName}:{nameof(LeakCheck)}"] = LeakCheck,
            [$"{SectionName}:{nameof(LanguageCheck)}"] = LanguageCheck,
        };

    /// <inheritdoc cref="ExaminerNotesSettings" path="/summary"/>
    [Required]
    public required ExaminerNotesSettings Notes { get; set; }

    /// <summary>
    /// How many times a flagged reply is regenerated before the turn settles for what it has. The cap stops a stubborn
    /// flaw or noisy checker from looping forever.
    /// </summary>
    [Range(0, int.MaxValue)]
    public required int MaxRevisions { get; set; }
}
