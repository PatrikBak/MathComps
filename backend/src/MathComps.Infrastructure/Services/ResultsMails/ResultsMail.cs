using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Mail;

namespace MathComps.Infrastructure.Services.ResultsMails;

/// <summary>
/// The mail telling a student that every problem they wrote about in one round is graded: their total, where their
/// marks and any comments on them are, and an invite to talk the round over on Discord.
/// </summary>
internal static class ResultsMail
{
    /// <summary>
    /// Renders the mail in the site's <see cref="MailLayout"/>.
    /// </summary>
    /// <param name="siteUrl"><inheritdoc cref="Options.SiteSettings.Url" path="/summary"/></param>
    /// <param name="year"><inheritdoc cref="MailLayout.Render" path="/param[@name='year']"/></param>
    /// <param name="content">What the mail says.</param>
    /// <returns>The subject and the HTML document.</returns>
    public static RenderedMail Render(string siteUrl, int year, ResultsMailContent content)
    {
        // The recipient's language
        var language = content.Language;

        // The mail's lines in the recipient's language
        var copy = new LocalizedCopy(language, "resultsMail");

        // The round as the mail names it
        var round = content.Round.InWords(language);

        // The subject line, naming the round
        var subject = copy.Format("subject", new { round });

        // The greeting and what the mail is about
        var lead = $"{MailLayout.Greeting(language, content.RecipientName)} {copy.Format("intro", new { round })}";

        // The total, written the way the site writes a score
        var total = copy.Format("total", new { total = HostedResults.ScoreText(content.Total) });

        // Where the marks and any comments on them are, with the way there
        var feedback = MailLayout.Paragraph(
            copy.Format("feedback"), new MailLink(content.RoundLink, copy.Format("roundLink")));

        // The invite: while the round is open, its problems wait for the day it closes
        var discordText = content.ClosesOn is { } closesOn
            ? copy.Format("discordBeforeClose", new { date = closesOn.DayAndMonth(language) })
            : copy.Format("discordAfterClose");

        // The invite, with the way in
        var discord = MailLayout.Paragraph(
            discordText, new MailLink(content.DiscordInvite, copy.Format("discordLink")));

        // The body: the lead, the total, the comments, the invite, and how to stop these mails
        var rows = string.Join(
            "\n",
            MailLayout.Paragraph(lead),
            MailLayout.Paragraph(total),
            feedback,
            discord,
            MailLayout.OptOut(language));

        // The body in the site's frame, the lead standing in as the inbox's preview
        return MailLayout.Render(new SiteLinks(siteUrl, language), year, subject, preview: lead, rows);
    }
}

/// <summary>
/// What a mail about a graded round says.
/// </summary>
/// <param name="Language">The language the student is written to in.</param>
/// <param name="RecipientName">The student's <see cref="Domain.EfCoreEntities.User.Username"/>, or null while they
/// have yet to choose one.</param>
/// <param name="Round">The round graded.</param>
/// <param name="Total">The student's total in the round.</param>
/// <param name="RoundLink">The address of the round's page, where the student reads their marks.</param>
/// <param name="DiscordInvite"><inheritdoc cref="Options.SiteSettings.DiscordInvite" path="/summary"/></param>
/// <param name="ClosesOn">
/// The day the round closes in the site's time zone while it is still open, and null once it has closed.
/// </param>
internal sealed record ResultsMailContent(
    Language Language,
    string? RecipientName,
    HostedRoundName Round,
    decimal Total,
    string RoundLink,
    string DiscordInvite,
    DateOnly? ClosesOn);
