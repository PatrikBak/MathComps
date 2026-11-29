using System.Collections.Immutable;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Tagging;

namespace MathComps.Infrastructure.Services.BulkImport;

/// <summary>
/// What a draft's tags do to the tags of the problem already at its slug. A draft owns only the tags that came with
/// an import: it puts on the slugs no row of the problem holds, and takes off the imported tags it no longer lists.
/// Every tag a person or a run put there, and every removed one, stays as it is.
/// </summary>
/// <param name="Dropped">The imported tags still on the problem that the draft no longer lists.</param>
/// <param name="AddedSlugs">The draft's slugs that no row of the problem holds, in draft order.</param>
internal record DraftTagChanges(ImmutableArray<ProblemTag> Dropped, ImmutableArray<string> AddedSlugs)
{
    /// <summary>
    /// The changes of a draft that leaves the problem's tags as they are.
    /// </summary>
    public static DraftTagChanges None { get; } = new([], []);

    /// <summary>
    /// Whether the draft changes the problem's tags at all.
    /// </summary>
    public bool ChangesAnything => !Dropped.IsEmpty || !AddedSlugs.IsEmpty;

    /// <summary>
    /// Decides what a draft's tags do to a problem's stored ones.
    /// </summary>
    /// <param name="stored">Every tag row of the problem, the removed ones included, each with its tag loaded.</param>
    /// <param name="draftSlugs">The draft's tag slugs, as the draft writes them.</param>
    /// <returns>The changes.</returns>
    public static DraftTagChanges Between(ICollection<ProblemTag> stored, IEnumerable<string> draftSlugs)
    {
        // The draft's tags, each once however it spells them, in draft order
        var wanted = TagSlug.DistinctCanonical(draftSlugs);

        // The imported tags still on the problem that the draft no longer lists
        var dropped = stored
            .Where(row => row is { CameWithImport: true, RemovedAt: null } && !wanted.Contains(row.Tag.Slug))
            .ToImmutableArray();

        // The slugs some row already holds, which stay as their row says, removed or not and whoever put them there
        var held = stored.Select(row => row.Tag.Slug).ToHashSet();

        // The draft's slugs no row holds
        var added = wanted.Where(slug => !held.Contains(slug)).ToImmutableArray();

        // Both together
        return new DraftTagChanges(dropped, added);
    }
}
