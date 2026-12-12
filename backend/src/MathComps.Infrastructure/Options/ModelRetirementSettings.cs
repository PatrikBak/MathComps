using System.ComponentModel.DataAnnotations;

namespace MathComps.Infrastructure.Options;

/// <summary>
/// How model ids are checked for going away: how often, how far ahead, where LiteLLM's list of retirement dates is
/// read from, and what that list calls each host.
/// </summary>
public class ModelRetirementSettings : PollingSettings
{
    /// <summary>
    /// Configuration section name for these settings.
    /// </summary>
    public const string SectionName = "ModelRetirement";

    /// <summary>
    /// How long before a model's retirement date it is reported.
    /// </summary>
    [Range(typeof(TimeSpan), "1.00:00:00", "365.00:00:00", ParseLimitsInInvariantCulture = true)]
    public TimeSpan WarnAhead { get; set; }

    /// <summary>
    /// The address of LiteLLM's public model list, which dates many hosts' retirements, a model's maker's own among
    /// them.
    /// </summary>
    [Required]
    public required Uri LiteLlmCatalogueUrl { get; set; }

    /// <summary>
    /// LiteLLM's name for each host the chat endpoint names another way, by the endpoint's name for it. A host missing
    /// here is looked up in LiteLLM's list under the endpoint's name for it.
    /// </summary>
    [Required]
    public required IReadOnlyDictionary<string, string> LiteLlmProviderNames { get; set; }
}
