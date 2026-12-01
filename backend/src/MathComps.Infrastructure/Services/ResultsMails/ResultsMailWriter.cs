using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Mail;
using MathComps.Shared.Extensions;
using Microsoft.Extensions.Options;

namespace MathComps.Infrastructure.Services.ResultsMails;

/// <summary>
/// An <see cref="IResultsMailWriter"/> naming the round from the taxonomy and linking into the site.
/// </summary>
/// <param name="localization">The names and addresses the taxonomy gives the competitions.</param>
/// <param name="siteSettings">Where the mail's links point, the Discord invite, and the zone its dates are in.</param>
public sealed class ResultsMailWriter(
    IMetadataLocalizationService localization,
    IOptions<SiteSettings> siteSettings) : IResultsMailWriter
{
    /// <inheritdoc/>
    public RenderedMail Write(CompletedEntry entry, DateTimeOffset now)
    {
        // The language the student is written to in
        var language = Language.OfCountry(entry.CountryCode);

        // What addresses the round's page in that language
        var roundSlug = HostedRoundSlug.Build(
            localization.GetNodeUrlSlugs(entry.CompetitionPath)[language], entry.SeasonStartYear);

        // The day the round closes where the site's dates are kept, while that is still ahead
        var closesOn = entry.ClosesAt > now ? entry.ClosesAt.DateIn(siteSettings.Value.TimeZone) : (DateOnly?)null;

        // The student, the round, their total, the ways in, and the close while it is ahead
        var content = new ResultsMailContent(
            language,
            entry.Username,
            HostedRoundName.Of(localization, language, entry.CompetitionPath, entry.SeasonStartYear),
            entry.Total,
            new SiteLinks(siteSettings.Value.Url, language).Competition(roundSlug),
            siteSettings.Value.DiscordInvite,
            closesOn);

        // The mail as the student reads it
        return ResultsMail.Render(siteSettings.Value.Url, now.Year, content);
    }
}
