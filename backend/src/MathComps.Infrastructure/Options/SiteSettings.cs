using System.ComponentModel.DataAnnotations;
using MathComps.Shared.Configuration;

namespace MathComps.Infrastructure.Options;

/// <summary>
/// Where the site lives, how it is reached, and the zone it gives its dates in.
/// </summary>
public class SiteSettings
{
    /// <summary>
    /// Configuration section name for these settings.
    /// </summary>
    public const string SectionName = "Site";

    /// <summary>
    /// Makes the zone bind from its name wherever the settings are bound, before the first of them is.
    /// </summary>
    static SiteSettings()
    {
        // The zone read from its IANA name
        TimeZoneInfoConverter.Register();
    }

    /// <summary>
    /// The site's public address, which every link out to it starts with.
    /// </summary>
    [Required]
    [Url]
    public required string Url { get; set; }

    /// <summary>
    /// The site's own mail address.
    /// </summary>
    [Required]
    [EmailAddress]
    public required string ContactAddress { get; set; }

    /// <summary>
    /// The invite to the site's Discord server.
    /// </summary>
    [Required]
    [Url]
    public required string DiscordInvite { get; set; }

    /// <summary>
    /// The time zone the site gives its dates in where the reader's own zone is unknown, set by its IANA name.
    /// </summary>
    [Required]
    public required TimeZoneInfo TimeZone { get; set; }
}
