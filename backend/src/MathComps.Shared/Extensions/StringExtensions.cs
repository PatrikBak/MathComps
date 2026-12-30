using System.Globalization;
using System.IO.Hashing;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Slugify;

namespace MathComps.Shared.Extensions;
/// <summary>
/// Provides extension methods for <see cref="string"/>.
/// </summary>
public static class StringExtensions
{
    /// <summary>
    /// Safely extracts a substring from a given starting point, without throwing an exception.
    /// It gracefully handles null strings, invalid start indices, and lengths that would
    /// extend beyond the end of the string.
    /// </summary>
    /// <param name="sourceText">The string to extract a preview from.</param>
    /// <param name="startIndex">The zero-based starting character position for the preview.</param>
    /// <param name="maxLength">The desired maximum length of the preview.</param>
    /// <returns>The preview substring. Returns an empty string if the source string is null,
    /// the startIndex is out of bounds.
    /// </returns>
    public static string PreviewAt(this string sourceText, int startIndex, int maxLength = 20)
    {
        // Nothing to preview from
        if (string.IsNullOrEmpty(sourceText) || startIndex >= sourceText.Length)
            return string.Empty;

        // Max length must be positive
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength), "Max length must be greater than zero.");

        // Start index must be non-negative
        if (startIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(startIndex), "Start index cannot be negative.");

        // Calculate the number of characters remaining in the string from the startIndex.
        var remainingLength = sourceText.Length - startIndex;

        // Determine the actual length of the preview. It's the smaller of two values:
        // the desired maxLength or the actual number of characters remaining.
        // This is the key step that prevents an ArgumentOutOfRangeException.
        var actualLength = Math.Min(maxLength, remainingLength);

        // Now that we have a guaranteed safe startIndex and actualLength,
        // we can confidently call Substring.
        return sourceText.Substring(startIndex, actualLength);
    }

    /// <summary>
    /// Hashes a text's UTF-8 bytes with SHA-256.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The lowercase hex digest.</returns>
    public static string ToSha256Hex(this string text)
        // The digest, in lowercase hex
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>
    /// Makes the CRC-32 checksum of a text's UTF-8 bytes, which tells a text from a damaged copy of it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The checksum as eight lowercase hex digits, the most significant first.</returns>
    public static string ToCrc32Hex(this string text)
        // Formatted from the number, since the library's bytes come least significant first
        => Crc32.HashToUInt32(Encoding.UTF8.GetBytes(text)).ToString("x8", CultureInfo.InvariantCulture);

    /// <summary>
    /// Converts a string to a URL-friendly slug.
    /// </summary>
    /// <param name="value">The string to convert.</param>
    /// <returns>A URL-friendly slug.</returns>
    public static string ToSlug(this string value) => new SlugHelper().GenerateSlug(value);

    /// <summary>
    /// Removes accents and diacritics from text.
    /// </summary>
    /// <param name="text">The text to normalize by removing accents.</param>
    /// <returns>Text with all diacritics removed (café → cafe, pôžitok → pozitok).</returns>
    public static string RemoveAccents(this string text)
    {
        // Normalize the text into so called canonical decomposition.
        var normalizedText = text.Normalize(NormalizationForm.FormD);

        // In canonical decomposition, so called non-spacing marks indicate modifications of a base character (i.e. diacritics).
        normalizedText = string.Concat(normalizedText.Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark));

        // Normalize these characters into default form.
        return normalizedText.Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Removes the specified suffix from the end of the string if it is present.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <param name="suffix">The suffix to remove when present.</param>
    /// <param name="comparisonType">String comparison option used to match the suffix.</param>
    /// <returns>The original string without the suffix if it was present; otherwise, the original string.</returns>
    public static string RemoveEnd(this string text, string suffix, StringComparison comparisonType = StringComparison.Ordinal)
    {
        // Text must exist
        if (text is null)
            throw new ArgumentNullException(nameof(text));

        // Suffix must exist
        if (string.IsNullOrEmpty(suffix))
            return text;

        // Remove suffix if it exists
        return text.EndsWith(suffix, comparisonType)
            ? text[..^suffix.Length]
            : text;
    }

    /// <summary>
    /// Reduces text to what it actually carries, so a whitespace-only value counts as no value at all.
    /// </summary>
    /// <param name="text">The text to reduce.</param>
    /// <returns>The trimmed text, or null when it carries nothing.</returns>
    public static string? TrimToNull(this string? text)
    {
        // An absent or blank value is the same thing: nothing was written.
        if (string.IsNullOrWhiteSpace(text))
            return null;

        // Otherwise keep the text without its surrounding whitespace.
        return text.Trim();
    }

    /// <summary>
    /// Closes text with a full stop unless it already ends in one, so a fragment written by somebody else reads as
    /// a sentence when another one is appended after it.
    /// </summary>
    /// <param name="text">The text to close.</param>
    /// <returns>The text ending in sentence punctuation; unchanged when it already did, or when it is blank.</returns>
    public static string EnsureSentenceEnd(this string text)
    {
        // Trailing whitespace would sit between the text and the stop, so it goes first.
        var trimmed = text.TrimEnd();

        // Nothing written needs nothing closed.
        if (trimmed.Length == 0)
            return trimmed;

        // Otherwise add the stop, unless the last character is already one.
        return trimmed[^1] is '.' or '!' or '?' ? trimmed : $"{trimmed}.";
    }

    /// <summary>
    /// Extracts the first substring matching the given regex pattern.
    /// </summary>
    /// <param name="text">The source text to search.</param>
    /// <param name="pattern">The regex pattern to match.</param>
    /// <returns>The matched substring, or null if no match was found.</returns>
    public static string? ExtractMatch(this string text, string pattern)
    {
        // Search for the pattern in the text
        var match = Regex.Match(text, pattern);
        return match.Success ? match.Value : null;
    }

    /// <summary>
    /// Reads a calendar date written the ISO way, <c>2026-12-31</c>.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <returns>The date, or null when the text is missing or holds no such date.</returns>
    public static DateOnly? ToIsoDateOrNull(this string? text)
        // Only the exact form, whatever the culture
        => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    /// <summary>
    /// Reads an instant written the ISO way, <c>2026-09-14T18:00:00+02:00</c>, as the same instant at offset zero. A
    /// text carrying no offset reads at the machine's own.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The instant in UTC.</returns>
    /// <exception cref="FormatException">The text holds no date and time.</exception>
    public static DateTimeOffset ToUtcInstant(this string text)
        // Read it at whatever offset it carries, then move it to zero
        => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();
}
