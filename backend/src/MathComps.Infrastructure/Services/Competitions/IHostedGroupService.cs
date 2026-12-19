using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// A service that declares a hosted group from its manifest: it upserts the group and makes the named rounds the
/// ones it runs, raising whatever the manifest names that is not there yet. A round it links may hold nothing, the
/// problems landing through their own drafts later.
/// </summary>
public interface IHostedGroupService
{
    /// <summary>
    /// Upserts the group under its slug, sets the texts of the nodes its rounds hang off, and makes exactly the named
    /// rounds the ones the group runs.
    /// </summary>
    /// <param name="manifest">The manifest to declare from.</param>
    /// <param name="dryRun">
    /// When true, every refusal still fires and the outcome is still worked out, but nothing is left behind. A
    /// clean dry run is the same answer the real one gives.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>What the declaration did, or would have done on a dry run.</returns>
    /// <exception cref="HostedGroupManifestException">Thrown when the manifest cannot be carried out.</exception>
    Task<HostedGroupDeclarationOutcome> DeclareAsync(
        HostedGroupManifest manifest, bool dryRun = false, CancellationToken cancellationToken = default);
}

/// <summary>
/// Thrown when a group manifest cannot be carried out: the document is wrong on its own terms, a path or a round
/// it names is not in the state it needs, or students have already entered on terms it would change.
/// </summary>
/// <param name="message">What is wrong with the manifest.</param>
public abstract class HostedGroupManifestException(string message) : Exception(message)
{
    /// <summary>
    /// Writes languages as the manifest's own keys are written, so a refusal names them the way the author did.
    /// </summary>
    /// <param name="languages">The languages to name.</param>
    /// <returns>The languages, lowercased and joined by commas.</returns>
    protected static string InWords(params IEnumerable<Language> languages) =>
        string.Join(", ", languages.Select(language => language.ToString().ToLowerInvariant()));
}

/// <summary>
/// Thrown when a manifest names no slug for its group.
/// </summary>
public sealed class HostedGroupSlugMissingException()
    : HostedGroupManifestException("The manifest carries no slug.");

/// <summary>
/// Thrown when a manifest names no instant its group opens at.
/// </summary>
public sealed class HostedGroupOpensAtMissingException()
    : HostedGroupManifestException("The manifest carries no opensAt.");

/// <summary>
/// Thrown when a manifest gives its group no clock.
/// </summary>
public sealed class HostedGroupClockMissingException()
    : HostedGroupManifestException("The manifest gives the group no clock.");

/// <summary>
/// Thrown when a manifest announces no problems for its group.
/// </summary>
public sealed class HostedGroupProblemCountMissingException()
    : HostedGroupManifestException("The manifest gives the group no problems.");

/// <summary>
/// Thrown when a manifest closes its group at or before it opens, so the group is never open.
/// </summary>
public sealed class HostedGroupClosesBeforeOpensException()
    : HostedGroupManifestException("The manifest closes the group before it opens.");

/// <summary>
/// Thrown when a manifest names no rounds for its group.
/// </summary>
public sealed class HostedGroupRoundsMissingException()
    : HostedGroupManifestException("The manifest names no rounds.");

/// <summary>
/// Thrown when a round a manifest names carries no competition path.
/// </summary>
public sealed class HostedRoundPathMissingException()
    : HostedGroupManifestException("A round carries no competitionPath.");

/// <summary>
/// Thrown when a round's path lies outside the hosted part of the taxonomy, so the group would claim a round of
/// somebody else's competition.
/// </summary>
/// <param name="path">The round's competition path.</param>
public sealed class HostedRoundOutsideRootException(string path)
    : HostedGroupManifestException($"'{path}' is not under '{HostedTaxonomy.RootSlug}'.");

/// <summary>
/// Thrown when a round's path lies under the parked proposals, whose problems no competition runs.
/// </summary>
/// <param name="path">The round's competition path.</param>
public sealed class HostedRoundUnderProposalsException(string path)
    : HostedGroupManifestException($"'{path}' is under '{HostedTaxonomy.ProposalsPath}'.");

/// <summary>
/// Thrown when a round a manifest names carries no season year.
/// </summary>
/// <param name="path">The round's competition path.</param>
public sealed class HostedRoundSeasonYearMissingException(string path)
    : HostedGroupManifestException($"'{path}' carries no seasonYear.");

/// <summary>
/// Thrown when a round of a group of several has no level, or one another round of the group runs at too, so
/// nothing tells its competition apart from its siblings.
/// </summary>
/// <param name="path">The round's competition path.</param>
public sealed class HostedRoundWithoutOwnLevelException(string path)
    : HostedGroupManifestException($"'{path}' needs a level no other round of the group runs at.");

/// <summary>
/// Thrown when the taxonomy cannot carry a round at a round's path.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="issues">The gaps the taxonomy has on the round's path, one per node it does not back.</param>
public sealed class HostedRoundPathUnplaceableException(string path, IEnumerable<TaxonomyRegistryIssue> issues)
    : HostedGroupManifestException(
        $"'{path}' cannot carry a round: "
        + string.Join("; ", issues.Select(issue => $"'{issue.Path}' has {issue.Gaps}"))
        + ".");

/// <summary>
/// Thrown when a round holds problems missing a statement or a solution in one of the site's languages.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="numbers">The numbers of the problems missing a statement or a solution in some language.</param>
public sealed class HostedRoundProblemsIncompleteException(string path, IEnumerable<int> numbers)
    : HostedGroupManifestException(
        $"'{path}' problem(s) {string.Join(", ", numbers)} lack a statement or a solution in one of the site's "
        + "languages.");

/// <summary>
/// Thrown when a round holding problems carries an embargo other than the instant its group closes at.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="visibleSince"><inheritdoc cref="Round.VisibleSince" path="/summary"/></param>
/// <param name="closesAt">The instant the group closes at.</param>
public sealed class HostedRoundEmbargoDisagreesException(
    string path, DateTimeOffset? visibleSince, DateTimeOffset closesAt)
    : HostedGroupManifestException(
        (visibleSince is { } instant ? $"'{path}' opens at {instant:O}" : $"'{path}' is already open")
        + $", but the group closes at {closesAt:O}. Fix the draft's visibleSince.");

/// <summary>
/// Thrown when a round holds problems, but not as many as its group announces.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="held">How many problems the round holds.</param>
/// <param name="announced">How many problems the group announces.</param>
public sealed class HostedRoundSizeDisagreesException(string path, int held, int announced)
    : HostedGroupManifestException($"'{path}' holds {held} problem(s), but the group announces {announced}.");

/// <summary>
/// Thrown when a round's names say nothing in some language the site is read in.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="languages">The languages the round's names leave out.</param>
public sealed class HostedRoundNamesMissingException(string path, IEnumerable<Language> languages)
    : HostedGroupManifestException($"'{path}' has no names in {InWords(languages)}.");

/// <summary>
/// Thrown when a round's names leave out its short name in one language.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="language">The language the name is left out of.</param>
public sealed class HostedRoundShortNameBlankException(string path, Language language)
    : HostedGroupManifestException($"'{path}' has no shortName in {InWords(language)}.");

/// <summary>
/// Thrown when a round's names leave out its full name in one language.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="language">The language the name is left out of.</param>
public sealed class HostedRoundFullNameBlankException(string path, Language language)
    : HostedGroupManifestException($"'{path}' has no fullName in {InWords(language)}.");

/// <summary>
/// Thrown when a round's names leave out its URL name in one language.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="language">The language the URL name is left out of.</param>
public sealed class HostedRoundUrlSlugBlankException(string path, Language language)
    : HostedGroupManifestException($"'{path}' has no urlSlug in {InWords(language)}.");

/// <summary>
/// Thrown when a round's URL name is not words of lowercase ASCII letters and digits joined by hyphens.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="language">The language the URL name is in.</param>
public sealed class HostedRoundUrlSlugMalformedException(string path, Language language)
    : HostedGroupManifestException(
        $"'{path}' has a urlSlug in {InWords(language)} that is not lowercase ASCII words joined by hyphens.");

/// <summary>
/// Thrown when a round's URL name is one another competition has, in any language, since a link would then lead to
/// two competitions.
/// </summary>
/// <param name="urlSlug">The URL name two competitions want.</param>
/// <param name="path">The competition path of the round that wants it.</param>
/// <param name="heldBy">The path of the other competition that has it.</param>
public sealed class HostedRoundUrlSlugClaimedException(string urlSlug, string path, string heldBy)
    : HostedGroupManifestException($"'{path}' wants the urlSlug '{urlSlug}', which '{heldBy}' already has.");

/// <summary>
/// Thrown when a round that has to say what it is leaves its description out of some language, or one that
/// describes itself in some languages does not in the others.
/// </summary>
/// <param name="path">The round's competition path.</param>
/// <param name="languages">The languages the round has no description in.</param>
public sealed class HostedRoundDescriptionMissingException(string path, IEnumerable<Language> languages)
    : HostedGroupManifestException($"'{path}' has no description in {InWords(languages)}.");

/// <summary>
/// Thrown when a manifest names a group a selection board was finalized into, which no manifest touches again.
/// </summary>
/// <param name="slug">The group's slug.</param>
public sealed class HostedGroupBoardFinalizedException(string slug)
    : HostedGroupManifestException($"A selection board was finalized into '{slug}', so it can no longer be declared.");

/// <summary>
/// Thrown when a manifest changes the window, clock, re-entry rule or size of a group students have entered.
/// </summary>
/// <param name="slug">The group's slug.</param>
public sealed class HostedGroupTermsLockedException(string slug)
    : HostedGroupManifestException(
        $"'{slug}' has been entered, so its window, clock, re-entry rule and size can no longer be changed.");

/// <summary>
/// Thrown when rounds a manifest names already belong to another group.
/// </summary>
/// <param name="paths">The competition paths of the rounds another group already runs.</param>
public sealed class HostedRoundRunByAnotherGroupException(IEnumerable<string> paths)
    : HostedGroupManifestException($"{string.Join(", ", paths)} already belong(s) to another group.");

/// <summary>
/// Thrown when a manifest drops rounds students have already entered.
/// </summary>
/// <param name="paths">The competition paths of the dropped rounds students have entered.</param>
public sealed class HostedEnteredRoundDroppedException(IEnumerable<string> paths)
    : HostedGroupManifestException(
        $"The manifest drops {string.Join(", ", paths)}, which students have already entered.");
