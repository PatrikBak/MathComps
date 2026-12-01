namespace MathComps.Infrastructure.Services.Mail;

/// <summary>
/// A link a paragraph of a mail ends on, on a line of its own.
/// </summary>
/// <param name="Href">The address the link opens.</param>
/// <param name="Label">The text the link shows.</param>
public sealed record MailLink(string Href, string Label);
