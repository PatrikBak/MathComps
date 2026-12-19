using MathComps.Cli.BulkImport.Manifest;
using MathComps.Domain.Localization;

namespace MathComps.Cli.BulkImport.Tests;

/// <summary>
/// Tests how a draft's folder-level metadata reads the instants that hold its round back.
/// </summary>
public class ManifestMetaTests
{
    /// <summary>
    /// An instant written with a zone's offset reads as the same instant in UTC, in the field it was written for
    /// and no other. A stored instant carries no offset, so the import could write nothing else.
    /// </summary>
    /// <param name="holdsSolutions">Whether the instant is the solutions date rather than the embargo.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_instant_written_with_an_offset_reads_as_utc(bool holdsSolutions)
    {
        // 18:00 in Bratislava's summer time.
        const string instant = "2026-09-14T18:00:00+02:00";

        // Metadata carrying it as the embargo or as the solutions date.
        var meta = new ManifestMeta(
            "csmo-a-iii", new ManifestSeason(2026), "2026-09-14",
            VisibleSince: holdsSolutions ? null : instant,
            SolutionsVisibleSince: holdsSolutions ? instant : null,
            Organization: null, Language.SK);

        // The round's fields the metadata reads.
        var round = meta.Round;

        // The field the instant was written in, and the one left empty.
        var (written, empty) = holdsSolutions
            ? (round.SolutionsVisibleSince, round.VisibleSince)
            : (round.VisibleSince, round.SolutionsVisibleSince);

        // The same instant, at offset zero.
        Assert.Equal(new DateTimeOffset(2026, 9, 14, 16, 0, 0, TimeSpan.Zero), written);
        Assert.Equal(TimeSpan.Zero, written!.Value.Offset);

        // And nothing in the other field.
        Assert.Null(empty);
    }
}
