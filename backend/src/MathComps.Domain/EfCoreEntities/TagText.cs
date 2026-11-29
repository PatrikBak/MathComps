using System.ComponentModel.DataAnnotations;
using MathComps.Domain.Localization;

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// A tag's name and description in one language.
/// </summary>
public class TagText
{
    /// <summary>
    /// Foreign key to the tag this text names.
    /// </summary>
    public required Guid TagId { get; set; }

    /// <summary>
    /// Navigation to the tag.
    /// </summary>
    public Tag Tag { get; set; } = null!;

    /// <summary>
    /// The language of this text.
    /// </summary>
    public required Language Language { get; set; }

    /// <summary>
    /// The tag's name.
    /// </summary>
    [MaxLength(100)]
    public required string Name { get; set; }

    /// <summary>
    /// What the tag covers and what it doesn't.
    /// </summary>
    public required string Description { get; set; }
}
