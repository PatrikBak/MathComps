using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MathComps.Shared.Io;

/// <summary>
/// File-reading helpers shared across the CLI tools.
/// </summary>
public static class FileUtilities
{
    /// <summary>
    /// Reads the whole text of a file at <paramref name="relativePath"/>, resolved against the app's base directory
    /// (not the working directory) so the read is independent of where the process was launched — content copied into
    /// the output directory.
    /// </summary>
    /// <param name="relativePath">Path to the file relative to the app's base directory (an absolute path is used
    /// as-is).</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The file's contents.</returns>
    public static async Task<string> ReadAppFileAsync(
        string relativePath, CancellationToken cancellationToken = default)
    {
        // Anchor on the base directory; an absolute relativePath wins, matching Path.Combine's rule.
        var resolvedPath = Path.Combine(AppContext.BaseDirectory, relativePath);

        // Read the whole file back.
        return await File.ReadAllTextAsync(resolvedPath, cancellationToken);
    }

    /// <summary>
    /// Reads the whole text of a file at <paramref name="relativePath"/>, resolved against the app's base directory
    /// like <see cref="ReadAppFileAsync"/>. For one-off reads outside the async request path, such as building a
    /// snapshot once at startup, where threading a token through DI construction isn't worth it.
    /// </summary>
    /// <param name="relativePath">Path to the file relative to the app's base directory (an absolute path is used
    /// as-is).</param>
    /// <returns>The file's contents.</returns>
    public static string ReadAppFile(string relativePath)
    {
        // Anchor on the base directory; an absolute relativePath wins, matching Path.Combine's rule.
        var resolvedPath = Path.Combine(AppContext.BaseDirectory, relativePath);

        // Read the whole file back.
        return File.ReadAllText(resolvedPath);
    }

    /// <summary>
    /// Reads the whole text of a required file within a folder, naming the file in the error when it isn't there.
    /// </summary>
    /// <param name="folder">The folder the file must be in.</param>
    /// <param name="fileName">The required file's name within the folder.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The file's contents.</returns>
    public static async Task<string> ReadRequiredAsync(
        string folder, string fileName, CancellationToken cancellationToken = default) =>
        // Read the whole file back.
        await File.ReadAllTextAsync(RequiredPath(folder, fileName), cancellationToken);

    /// <summary>
    /// Reads all the bytes of a required file within a folder, naming the file in the error when it isn't there.
    /// </summary>
    /// <param name="folder">The folder the file must be in.</param>
    /// <param name="relativePath">The required file's path within the folder.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The file's bytes.</returns>
    public static async Task<byte[]> ReadRequiredBytesAsync(
        string folder, string relativePath, CancellationToken cancellationToken = default) =>
        // Read the whole file back.
        await File.ReadAllBytesAsync(RequiredPath(folder, relativePath), cancellationToken);

    /// <summary>
    /// Hashes a file's bytes. SHA-256 hex, chosen for being the boring default rather than for any property of the
    /// content — this only ever answers "are these the same bytes".
    /// </summary>
    /// <param name="path">Absolute path to the file to hash.</param>
    /// <returns>The lowercase hex digest.</returns>
    public static string HashFile(string path)
    {
        // Streamed, so a large file never sits in memory whole
        using var stream = File.OpenRead(path);

        // The digest, lowercased so a hash recorded on any platform compares equal
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>
    /// Writes a path out in full: "." and ".." are taken out as written, then every symbolic link on the way is
    /// followed. So a path through a link and the direct one come out the same. A part nothing is at yet stays as
    /// written.
    /// </summary>
    /// <param name="path">The path, absolute or from the working directory.</param>
    /// <returns>The path with no link in it.</returns>
    public static string ResolveLinks(string path)
    {
        // The path in full, without "." and ".."
        var full = Path.GetFullPath(path);

        // The root, which is no link
        var resolved = Path.GetPathRoot(full)!;

        // Every name under it in turn
        foreach (var name in full[resolved.Length..].Split(
            Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            // The path so far
            var next = new FileInfo(Path.Combine(resolved, name));

            // A link leads elsewhere, and the way there can hold links of its own
            resolved = next.LinkTarget is null
                ? next.FullName
                : ResolveLinks(next.ResolveLinkTarget(returnFinalTarget: true)!.FullName);
        }

        // Nothing left to follow
        return resolved;
    }

    /// <summary>
    /// Whether a file is there and holds other JSON than the given one. How the JSON is laid out doesn't count, and a
    /// file which doesn't read as JSON holds something else.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="json">The JSON to compare it with.</param>
    /// <returns>Whether writing the JSON there would change what the file says.</returns>
    public static bool HoldsOtherJson(string path, string json)
    {
        // Nothing there is nothing lost
        if (!File.Exists(path))
            return false;

        try
        {
            // Layout doesn't count, only what the JSON says
            return !JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(path)), JsonNode.Parse(json));
        }
        catch (JsonException)
        {
            // A file which is no JSON holds something else
            return true;
        }
    }

    /// <summary>
    /// Resolves a required file within a folder, naming the file in the error when it isn't there.
    /// </summary>
    /// <param name="folder">The folder the file must be in.</param>
    /// <param name="relativePath">The required file's path within the folder.</param>
    /// <returns>The file's path.</returns>
    /// <exception cref="FileNotFoundException">The file isn't there.</exception>
    private static string RequiredPath(string folder, string relativePath)
    {
        // The file within the folder.
        var path = Path.Combine(folder, relativePath);

        // A missing file, or one whose folder is missing, is refused with an error naming it.
        if (!File.Exists(path))
            throw new FileNotFoundException($"Required file '{relativePath}' not found in '{folder}'.", path);

        // Hand back the path to read.
        return path;
    }
}
