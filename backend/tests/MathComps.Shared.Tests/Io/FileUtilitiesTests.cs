using MathComps.Shared.Io;

namespace MathComps.Shared.Tests.Io;

/// <summary>
/// Tests for <see cref="FileUtilities"/>: that two spellings of one place resolve to one path, and that a file counts
/// as holding something else where its JSON says something else or can't be read.
/// </summary>
public sealed class FileUtilitiesTests : IDisposable
{
    /// <summary>
    /// The temporary folder everything lives in.
    /// </summary>
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("file-utilities-tests");

    /// <summary>
    /// A link in the middle of a path is followed, and so is a link on the way to where it leads. A part nothing is at
    /// yet stays as written.
    /// </summary>
    [Fact]
    public void ResolveLinks_follows_every_link_on_the_way()
    {
        // A folder, a link to its parent, and a second link which goes to the folder through the first one
        var inner = _root.CreateSubdirectory(Path.Combine("real", "inner"));
        var near = Path.Combine(_root.FullName, "near");
        var far = Path.Combine(_root.FullName, "far");
        Directory.CreateSymbolicLink(near, inner.Parent!.FullName);
        Directory.CreateSymbolicLink(far, Path.Combine(near, "inner"));

        // The direct way in
        var direct = FileUtilities.ResolveLinks(Path.Combine(inner.FullName, "new.txt"));

        // The way through the links comes out the same
        Assert.Equal(direct, FileUtilities.ResolveLinks(Path.Combine(far, "new.txt")));

        // No link is left in the path
        Assert.EndsWith(Path.Combine("real", "inner", "new.txt"), direct);
    }

    /// <summary>
    /// Other JSON, or a file which no longer reads as JSON, counts as something else. A file which isn't there, or one
    /// which says the same in another layout, is free to write over.
    /// </summary>
    /// <param name="written">What the file says; null when there is none.</param>
    /// <param name="other">Whether it holds something else.</param>
    [Theory]
    [InlineData(null, false)]
    [InlineData(/*lang=json,strict*/ "{\n  \"mark\": 6\n}", false)]
    [InlineData(/*lang=json,strict*/ "{\"mark\":5}", true)]
    [InlineData("{\"mark\":6", true)]
    public async Task HoldsOtherJson_tells_a_change_from_a_new_layout(string? written, bool other)
    {
        // Where the results would go
        var path = Path.Combine(_root.FullName, "results.json");

        // The file as somebody left it, where there is one
        if (written is not null)
            await File.WriteAllTextAsync(path, written);

        // Held against what would be written
        Assert.Equal(other, FileUtilities.HoldsOtherJson(path, /*lang=json,strict*/ "{\"mark\":6}"));
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // The temporary places
        _root.Delete(recursive: true);
}
