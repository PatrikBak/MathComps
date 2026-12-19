using System.ComponentModel.DataAnnotations;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// What one language says about a competition the site hosts: its names, what it is called in a URL, and what it is.
/// One row per node and language, the stored counterpart of <see cref="LocalizedNode"/>.
/// </summary>
/// <remarks>
/// Keyed by the node's path. A node is registered here before anything raises its <see cref="Competition"/> row, as
/// a node the taxonomy files list is registered before its first import.
/// </remarks>
public class CompetitionText
{
    /// <summary>
    /// The path of the competition these texts name.
    /// </summary>
    [MaxLength(200)]
    public required string CompetitionPath { get; set; }

    /// <summary>
    /// The language of these texts.
    /// </summary>
    public required Language Language { get; set; }

    /// <inheritdoc cref="LocalizedNode" path="/param[@name='ShortName']"/>
    [MaxLength(200)]
    public required string ShortName { get; set; }

    /// <inheritdoc cref="LocalizedNode" path="/param[@name='FullName']"/>
    [MaxLength(200)]
    public required string FullName { get; set; }

    /// <inheritdoc cref="LocalizedNode" path="/param[@name='UrlSlug']"/>
    [MaxLength(100)]
    public string? UrlSlug { get; set; }

    /// <inheritdoc cref="LocalizedNode" path="/param[@name='Description']"/>
    public string? Description { get; set; }
}
