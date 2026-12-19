using MathComps.Domain.Contracts.Competitions;

namespace MathComps.Domain.Taxonomy;

/// <summary>
/// Where the site's own competitions and the problems written for them sit in the taxonomy. They are ordinary
/// competition nodes with ordinary rounds and problems, so the only thing that needs naming is which node is
/// which.
/// </summary>
public static class HostedTaxonomy
{
    /// <summary>
    /// The root node every hosted competition hangs off.
    /// </summary>
    /// <remarks>
    /// Below it sits one node per category, and below each of those one node per group the site runs. A group of
    /// a single competition needs no level to tell it apart, so its node may instead sit outside the category
    /// nodes: the practice one right under the root, every other under <c>special</c>
    /// (<c>mathcomps-special-school_a</c>). A group is called by its node's short name, so such a node needs a
    /// name that reads on its own. One under <c>special</c> also says what the contest is, in a description. A
    /// group node is shared across every season it runs in, so its registered name has to be season-independent:
    /// <c>November</c>, never <c>November 2026</c>. Which year a group ran in is its round's season, and a name
    /// carrying a year would be wrong for every season but the first. The names of every node under the root are
    /// rows of <see cref="EfCoreEntities.CompetitionText"/>.
    /// </remarks>
    public const string RootSlug = "mathcomps";

    /// <summary>
    /// The node every group of a single competition hangs off, bar the practice one, which sits right under the
    /// root.
    /// </summary>
    public const string SpecialPath = $"{RootSlug}-special";

    /// <summary>
    /// The node holding problems none of the site's competitions run.
    /// </summary>
    /// <remarks>
    /// A candidate waits here until finalizing a selection board moves it into a cycle's round, and keeps the row
    /// it has always had. Nothing is entered into it, so no hosted group may claim its rounds.
    ///
    /// A proposal parked here is quoted by its <see cref="EfCoreEntities.Proposal.Number"/>, so the problem numbers
    /// in these rounds only say where the rows are stored, and may run with gaps.
    /// </remarks>
    public const string ProposalsPath = $"{RootSlug}-proposals";

    /// <summary>
    /// The embargo every round under <see cref="ProposalsPath"/> carries, far enough ahead that it never opens.
    /// </summary>
    /// <remarks>
    /// The archive leaves the proposals out whatever their rounds say, so this is the second lock on them.
    /// </remarks>
    public static readonly DateTimeOffset ProposalsVisibleSince = new(9999, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The level each category node stands for, keyed by that node's slug. A node outside this map runs at no
    /// level, which only a group's sole competition may do.
    /// </summary>
    private static readonly Dictionary<string, HostedCompetitionCategory> _categoriesBySlug = new()
    {
        ["elementary"] = HostedCompetitionCategory.Elementary,
        ["intermediate"] = HostedCompetitionCategory.Intermediate,
        ["advanced"] = HostedCompetitionCategory.Advanced,
    };

    /// <summary>
    /// Reads which level a hosted round runs at from the path of the node it hangs off.
    /// </summary>
    /// <param name="competitionPath">The node's path (e.g. <c>mathcomps-advanced-november</c>).</param>
    /// <returns>The category, or null for a node that sits outside the levels.</returns>
    public static HostedCompetitionCategory? CategoryOf(string competitionPath)
    {
        // The category sits one below the root, so it is the second segment of the path.
        var segments = competitionPath.Split('-');

        // A path that never reaches a category names no level.
        return segments.Length >= 2 && _categoriesBySlug.TryGetValue(segments[1], out var category)
            ? category
            : null;
    }
}
