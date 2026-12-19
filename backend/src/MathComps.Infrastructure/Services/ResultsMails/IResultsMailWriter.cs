using MathComps.Infrastructure.Services.Mail;

namespace MathComps.Infrastructure.Services.ResultsMails;

/// <summary>
/// Writes the mail telling a student their graders are done with a round.
/// </summary>
public interface IResultsMailWriter
{
    /// <summary>
    /// Writes one student's mail.
    /// </summary>
    /// <param name="entry">The entry the graders are done with.</param>
    /// <param name="now">The instant the grading finished.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The subject and the HTML document.</returns>
    Task<RenderedMail> WriteAsync(
        CompletedEntry entry, DateTimeOffset now, CancellationToken cancellationToken = default);
}
