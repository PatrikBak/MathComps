using MathComps.Infrastructure.Options;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// The made-up site the tests send mail from and link into, as the <c>Site</c> section configures it.
/// </summary>
internal static class TestSite
{
    /// <inheritdoc cref="SiteSettings.Url" path="/summary"/>
    public const string Url = "https://mathcomps.test";

    /// <inheritdoc cref="SiteSettings.ContactAddress" path="/summary"/>
    private const string ContactAddress = "contact@mathcomps.test";

    /// <inheritdoc cref="SiteSettings.DiscordInvite" path="/summary"/>
    private const string DiscordInvite = "https://discord.test/invite";

    /// <summary>
    /// The IANA name of the zone the site gives its dates in.
    /// </summary>
    private const string TimeZoneName = "Europe/Bratislava";

    /// <summary>
    /// The site's settings, as the <c>Site</c> section binds them.
    /// </summary>
    public static SiteSettings Settings => new()
    {
        Url = Url,
        ContactAddress = ContactAddress,
        DiscordInvite = DiscordInvite,
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneName),
    };

    /// <summary>
    /// The site's <c>Site</c> section as configuration entries.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> Configuration { get; } = new Dictionary<string, string?>
    {
        [$"{SiteSettings.SectionName}:{nameof(SiteSettings.Url)}"] = Url,
        [$"{SiteSettings.SectionName}:{nameof(SiteSettings.ContactAddress)}"] = ContactAddress,
        [$"{SiteSettings.SectionName}:{nameof(SiteSettings.DiscordInvite)}"] = DiscordInvite,
        [$"{SiteSettings.SectionName}:{nameof(SiteSettings.TimeZone)}"] = TimeZoneName,
    };
}
