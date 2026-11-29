using System.Collections.Immutable;

namespace MathComps.Domain.Tagging;

/// <summary>
/// The rule two spellings of a tag slug are compared by.
/// </summary>
public static class TagSlug
{
    /// <summary>
    /// Canonicalizes a slug for comparison: trims surrounding whitespace and lowercases it, matching the
    /// lowercase-kebab convention the stored slugs use. Shared so every slug comparison folds the same way: a
    /// divergence would let a slug pass validation yet fail to resolve.
    /// </summary>
    /// <param name="slug">The slug to canonicalize.</param>
    /// <returns>The canonical slug.</returns>
    public static string Canonicalize(string slug) => slug.Trim().ToLowerInvariant();

    /// <summary>
    /// Canonicalizes every slug and keeps each canonical one once, so two spellings of one slug count as one tag.
    /// </summary>
    /// <param name="slugs">The slugs as written.</param>
    /// <returns>The distinct canonical slugs, in the order they first appear.</returns>
    public static ImmutableArray<string> DistinctCanonical(IEnumerable<string> slugs) =>
        // Each slug canonicalized, each canonical slug once
        [.. slugs.Select(Canonicalize).Distinct()];
}
