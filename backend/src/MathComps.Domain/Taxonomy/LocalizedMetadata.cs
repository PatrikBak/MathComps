using System.Collections.Immutable;

namespace MathComps.Domain.Taxonomy;

#region Building Blocks

/// <summary>
/// What one locale says about a competition node: what it is shown as, short and full, what it is addressed by in a
/// URL, and what it is. Carried by every node, whatever depth it sits at.
/// </summary>
/// <param name="ShortName">The name shown where space is short.</param>
/// <param name="FullName">The name shown where there is room for it.</param>
/// <param name="UrlSlug">
/// What the competition is called in a URL in this language: ASCII, lowercase, words joined by hyphens. Null for a
/// node nothing addresses by name.
/// </param>
/// <param name="Description">
/// What the competition is, in a sentence or two. Null for a node whose name already says it.
/// </param>
public record LocalizedNode(string ShortName, string FullName, string? UrlSlug = null, string? Description = null);

#endregion

#region Composite Types

/// <summary>
/// Localized display names for one locale, deserialized directly from a metadata.{locale}.json file: a name
/// for every competition node at any depth, plus the season-label template.
/// </summary>
/// <param name="Nodes">What the locale says about every competition node, keyed by its path
/// (e.g. "csmo", "csmo-a", "csmo-a-iii").</param>
/// <param name="SeasonFormat">Template for season labels with {number}, {start}, {end} placeholders.</param>
public record PerLocaleMetadata(
    ImmutableDictionary<string, LocalizedNode> Nodes,
    string SeasonFormat)
{
    /// <summary>
    /// Gets the formatted season label by replacing placeholders in the season format template. A season runs
    /// across two calendar years, so the one it ends in follows from the one it started in.
    /// </summary>
    /// <param name="editionNumber">The edition/year number of the competition.</param>
    /// <param name="startYear">The calendar year when the season started.</param>
    /// <returns>Formatted season label.</returns>
    public string GetSeasonLabel(int editionNumber, int startYear) =>
        SeasonFormat
            .Replace("{number}", editionNumber.ToString())
            .Replace("{start}", startYear.ToString())
            .Replace("{end}", (startYear + 1).ToString());

    /// <summary>
    /// Gets what the locale says about the competition node a path addresses, whatever depth it sits at.
    /// </summary>
    /// <param name="path">The node's path (e.g. "csmo", "csmo-a", "csmo-a-iii", "memo-i").</param>
    /// <returns>The localized node, or null if not found.</returns>
    public LocalizedNode? GetNode(string path) =>
        // One map at any depth, a competition's own path included.
        Nodes.GetValueOrDefault(path);
}

#endregion
