using System.Collections.Immutable;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MathComps.Shared.Serialization;

/// <summary>
/// Extension methods for JSON serialization operations.
/// </summary>
public static class JsonExtensions
{
    /// <summary>
    /// Creates base JSON serializer options with common configuration.
    /// </summary>
    /// <param name="writeIndented">Whether to format the JSON with indentation.</param>
    /// <returns>Configured JsonSerializerOptions instance.</returns>
    private static JsonSerializerOptions CreateOptions(bool writeIndented) => new()
    {
        // Use camelCase for property names to match JavaScript conventions
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // Ignore null values to reduce output size
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

        // Preserve diacritics and special characters in the output
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,

        // Convert enums to their string names
        Converters = { new JsonStringEnumConverter() },

        // Set indentation preference
        WriteIndented = writeIndented
    };

    /// <summary>
    /// Cached JSON serializer options for compact output (default).
    /// </summary>
    private static readonly JsonSerializerOptions _compactOptions = CreateOptions(writeIndented: false);

    /// <summary>
    /// Cached JSON serializer options for indented output.
    /// </summary>
    private static readonly JsonSerializerOptions _indentedOptions = CreateOptions(writeIndented: true);

    /// <summary>
    /// Cached JSON serializer options for compact JSON a JavaScript program reads: an enum's name is in camel case
    /// like a property's, and a property holding null is written.
    /// </summary>
    private static readonly JsonSerializerOptions _scriptOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Cached JSON serializer options for reading JSON whose property names are lower snake case, holding it to the
    /// shape the target type declares.
    /// </summary>
    private static readonly JsonSerializerOptions _snakeCaseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>
    /// Cached JSON serializer options for reading camel case JSON, holding it to exactly the shape the target type
    /// declares.
    /// </summary>
    private static readonly JsonSerializerOptions _strictOptions = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>
    /// Matches one escape of a JSON string: a backslash with the character after it, or with a <c>u</c> and its four
    /// digits, which are captured. Taking the escape whole is what keeps the second backslash of <c>\\</c> from
    /// starting an escape of its own.
    /// </summary>
    private static readonly Regex _escapePattern = new(
        @"\\(?:u([0-9A-Fa-f]{4})|.)", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>
    /// Serializes an object to a JSON string using consistent options across the application.
    /// </summary>
    /// <typeparam name="T">The type of object to serialize.</typeparam>
    /// <param name="value">The object to serialize.</param>
    /// <param name="writeIndented">Whether to format the JSON with indentation for readability. Defaults to true for readable output.</param>
    /// <returns>A JSON string representation of the object.</returns>
    public static string ToJson<T>(this T value, bool writeIndented = true)
        // Simple proxy with the right options
        => JsonSerializer.Serialize(value, writeIndented ? _indentedOptions : _compactOptions);

    /// <summary>
    /// Serializes an object to one line of JSON for a JavaScript program: an enum's name is in camel case like a
    /// property's, a property holding null is written, and text is escaped as its <c>JSON.stringify</c> escapes it.
    /// </summary>
    /// <typeparam name="T">The type of object to serialize.</typeparam>
    /// <param name="value">The object to serialize.</param>
    /// <returns>The JSON.</returns>
    public static string ToScriptJson<T>(this T value)
        // The serializer escapes characters a script writes as they are, such as an emoji
        => _escapePattern.Replace(JsonSerializer.Serialize(value, _scriptOptions), AsScriptWrites);

    /// <summary>
    /// Deserializes a JSON string to an object using compact JSON options.
    /// </summary>
    /// <typeparam name="T">The type of object to deserialize.</typeparam>
    /// <param name="json">The JSON string to deserialize.</param>
    /// <returns>The deserialized object.</returns>
    public static T FromJson<T>(this string json)
        => JsonSerializer.Deserialize<T>(json, _compactOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize JSON to type {typeof(T).Name}");

    /// <summary>
    /// Deserializes a JSON string of camel case property names, held to the shape the target type declares. Every
    /// constructor parameter without a default has to be present and only a nullable one may be null. A property the
    /// type lacks is refused, and so is one written twice.
    /// </summary>
    /// <typeparam name="T">The type of object to deserialize.</typeparam>
    /// <param name="json">The JSON string.</param>
    /// <returns>The deserialized object.</returns>
    /// <exception cref="JsonException">The text is no JSON of that shape.</exception>
    public static T FromStrictJson<T>(this string json)
        // The JSON read against the target type's shape, a null document refused
        => JsonSerializer.Deserialize<T>(json, _strictOptions)
            ?? throw new JsonException($"A null document holds no {typeof(T).Name}.");

    /// <summary>
    /// Deserializes a stream of JSON whose property names are lower snake case, the way many outside services write
    /// them. Every constructor parameter without a default has to be present, and only a nullable one may be null, so
    /// JSON whose shape changed fails here.
    /// </summary>
    /// <typeparam name="T">The type of object to deserialize.</typeparam>
    /// <param name="json">The stream of JSON.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The deserialized object.</returns>
    public static async Task<T> FromSnakeCaseJsonAsync<T>(this Stream json, CancellationToken cancellationToken)
        // The JSON read against the target type's shape, a null document refused
        => await JsonSerializer.DeserializeAsync<T>(json, _snakeCaseOptions, cancellationToken)
            ?? throw new InvalidOperationException($"Failed to deserialize JSON to type {typeof(T).Name}");

    /// <summary>
    /// Doubles the backslash of every <c>\t</c>, <c>\b</c>, <c>\f</c> and <c>\r</c> escape in a JSON text, so each
    /// decodes to a backslash and a letter instead of a control character. That is what a writer meant who left the
    /// backslash of a command single. Every other escape, <c>\\</c> and <c>\n</c> included, stays as it is.
    /// </summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The text with those escapes doubled.</returns>
    public static string DoubleControlEscapes(this string json)
        // Each escape read as a pair, the ones naming a control character doubled
        => _escapePattern.Replace(
            json, escape => escape.Value[1] is 't' or 'b' or 'f' or 'r' ? @"\" + escape.Value : escape.Value);

    /// <summary>
    /// Reads a JSON document of objects nested to any depth, with text at every leaf, as each text under its path:
    /// the names of the properties leading down to it, joined by dots.
    /// </summary>
    /// <param name="json">The document.</param>
    /// <returns>Each text by its path.</returns>
    public static ImmutableDictionary<string, string> FlattenJson(this string json)
        // Every leaf under the document's root
        => Leaves(JsonNode.Parse(json), path: "").ToImmutableDictionary();

    /// <summary>
    /// Writes one escape the way a script would.
    /// </summary>
    /// <param name="escape">A match of <see cref="_escapePattern"/>.</param>
    /// <returns>The character itself, or the escape a script writes for it.</returns>
    private static string AsScriptWrites(Match escape)
    {
        // An escape of one character is already the one a script writes
        if (!escape.Groups[1].Success)
            return escape.Value;

        // The character the serializer wrote by its number
        var character = (char)int.Parse(
            escape.Groups[1].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        // A control character stays escaped, in the lowercase digits a script writes
        return character < ' ' ? escape.Value.ToLowerInvariant() : character.ToString();
    }

    /// <summary>
    /// Walks one node of a document of nested objects down to the texts at its leaves.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="path">The node's path, empty for the document's root.</param>
    /// <returns>Each text under the node, by its path.</returns>
    private static IEnumerable<KeyValuePair<string, string>> Leaves(JsonNode? node, string path) => node switch
    {
        // An object leads on to each of its properties, under its own path
        JsonObject properties => properties.SelectMany(property =>
            Leaves(property.Value, path.Length == 0 ? property.Key : $"{path}.{property.Key}")),

        // Text is a leaf
        JsonValue text when text.GetValueKind() == JsonValueKind.String => [new(path, text.GetValue<string>())],

        // A list, a number, a boolean or a null has no place in such a document
        _ => throw new JsonException($"'{path}' holds neither an object nor text."),
    };
}
