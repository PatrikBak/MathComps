using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// A hosted group as its manifest describes it: when it is open, how long its clock is, how many problems it sets,
/// and which rounds it runs. A round it names may hold nothing yet, the problems landing through their own drafts
/// later.
/// </summary>
/// <param name="Slug"><inheritdoc cref="HostedGroup.Slug" path="/summary"/></param>
/// <param name="OpensAt"><inheritdoc cref="HostedGroup.OpensAt" path="/summary"/></param>
/// <param name="ClosesAt"><inheritdoc cref="HostedGroup.ClosesAt" path="/summary"/></param>
/// <param name="ClockMinutes"><inheritdoc cref="HostedGroup.ClockMinutes" path="/summary"/></param>
/// <param name="AllowsReentry"><inheritdoc cref="HostedGroup.AllowsReentry" path="/summary"/></param>
/// <param name="ProblemCount"><inheritdoc cref="HostedGroup.ProblemCount" path="/summary"/></param>
/// <param name="Rounds"><inheritdoc cref="HostedGroup.Rounds" path="/summary"/></param>
public record HostedGroupManifest(
    string Slug,
    DateTimeOffset OpensAt,
    DateTimeOffset? ClosesAt,
    int ClockMinutes,
    bool AllowsReentry,
    int ProblemCount,
    IReadOnlyList<HostedGroupRoundRef> Rounds);

/// <summary>
/// Names one of the rounds a group runs, which declaring the group raises when no draft has raised it yet, and says
/// what the node it hangs off is called. Its problems may still be on their way: a round stands empty until the ones
/// it will ask are picked.
/// </summary>
/// <param name="CompetitionPath">
/// The path of the node the round hangs off.
/// </param>
/// <param name="SeasonYear">The calendar year the round's season starts in.</param>
/// <param name="Names">
/// What each language says about the node: its names, its URL name and what it is.
/// </param>
public record HostedGroupRoundRef(
    string CompetitionPath, int SeasonYear, IReadOnlyDictionary<Language, LocalizedNode> Names)
{
    /// <summary>
    /// The node's texts as the rows the taxonomy keeps them in, one per language.
    /// </summary>
    public IReadOnlyList<CompetitionText> Texts =>
        [.. Names.Select(named => new CompetitionText
        {
            CompetitionPath = CompetitionPath,
            Language = named.Key,
            ShortName = named.Value.ShortName,
            FullName = named.Value.FullName,
            UrlSlug = named.Value.UrlSlug,

            // A blank description is stored as none
            Description = string.IsNullOrWhiteSpace(named.Value.Description) ? null : named.Value.Description,
        })];
}
