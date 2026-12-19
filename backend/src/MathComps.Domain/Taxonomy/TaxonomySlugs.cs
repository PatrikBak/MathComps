namespace MathComps.Domain.Taxonomy;

/// <summary>
/// The canonical slug formulas for the competition taxonomy — how a node and a problem are keyed across the
/// whole system (registry name maps, persisted entities, derived references). One definition so every layer
/// composes the same key; pure string logic, so it's testable on its own.
/// </summary>
public static class TaxonomySlugs
{
    /// <summary>
    /// Derives a problem's slug — <c>{editionNumber}-{competitionPath}-{order}</c>.
    /// </summary>
    /// <param name="editionNumber">The season's edition number (ročník), e.g. 75.</param>
    /// <param name="competitionPath">The competition node's path, e.g. <c>csmo-a-iii</c>.</param>
    /// <param name="order">The problem's 1-based position within the competition.</param>
    /// <returns>The problem slug (e.g. <c>75-csmo-a-iii-1</c>).</returns>
    public static string ProblemSlug(int editionNumber, string competitionPath, int order) =>
        // The path is already canonical, so just bracket it with the edition number and order.
        $"{editionNumber}-{competitionPath}-{order}";

    /// <summary>
    /// Joins a taxonomy node's own slug to its parent's path.
    /// </summary>
    /// <param name="parentPath">The parent's path, or null at a root.</param>
    /// <param name="slug">The node's own slug, which must carry no hyphen.</param>
    /// <returns>The node's path (e.g. <c>csmo-a-iii</c>).</returns>
    /// <exception cref="InvalidOperationException">Thrown when the slug is not a single path segment.</exception>
    public static string ComposePath(string? parentPath, string slug)
    {
        // A slug carrying the separator would make the path it lands in ambiguous, so refuse it at the source.
        if (!IsPathSegment(slug))
            throw new InvalidOperationException(
                $"Taxonomy slug '{slug}' is not a single path segment " +
                "(lowercase letters and digits, words joined by '_').");

        // A root has nothing above it to join to.
        return parentPath is null ? slug : $"{parentPath}-{slug}";
    }

    /// <summary>
    /// Whether a path names a node inside another node's branch — the node itself, or anything below it. The
    /// separator has to be part of the match: without it <c>csmo-z1</c> would claim <c>csmo-z10</c>, which is a
    /// sibling and not a descendant.
    /// </summary>
    /// <param name="path">The node's path (e.g. <c>csmo-a-iii</c>).</param>
    /// <param name="branchPath">The path of the branch to test against (e.g. <c>csmo-a</c>).</param>
    /// <returns>True when the path is the branch or sits under it.</returns>
    public static bool IsAtOrUnder(string path, string branchPath) =>
        // Either it is the branch, or it extends the branch across the separator.
        path == branchPath || path.StartsWith($"{branchPath}-", StringComparison.Ordinal);

    /// <summary>
    /// Whether a slug is a single path segment: words of lowercase letters and digits joined by single
    /// underscores (<c>school_a</c>), with no separator in it. A segment carrying the separator would collide
    /// with the branch its prefix names: <c>a-b</c> under <c>csmo</c> reads as a node of the <c>csmo-a</c> branch.
    /// </summary>
    /// <param name="slug">The slug to check.</param>
    /// <returns>True when the slug is a single segment.</returns>
    public static bool IsPathSegment(string slug) =>
        AreWordsJoinedBy(slug, '_');

    /// <summary>
    /// Whether a name is fit for a URL: words of lowercase ASCII letters and digits joined by single hyphens
    /// (<c>county-a</c>).
    /// </summary>
    /// <param name="urlSlug">The name to check.</param>
    /// <returns>True when the name is words joined by hyphens.</returns>
    public static bool IsUrlSlug(string urlSlug) =>
        AreWordsJoinedBy(urlSlug, '-');

    /// <summary>
    /// Whether a text is lowercase ASCII words joined by single separators, with none at either end.
    /// </summary>
    /// <param name="text">The text to check.</param>
    /// <param name="separator">The character the words are joined by.</param>
    /// <returns>True when the text is words joined by the separator.</returns>
    private static bool AreWordsJoinedBy(string text, char separator) =>
        // Each word is lowercase letters and digits, and never empty. An empty text, a separator at either end
        // and two in a row each leave an empty word.
        text.Split(separator).All(word =>
            word.Length > 0 && word.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9')));
}
