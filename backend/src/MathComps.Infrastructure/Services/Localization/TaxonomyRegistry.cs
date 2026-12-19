using System.Collections.Immutable;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Resources;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Constants;
using MathComps.Shared.Serialization;

namespace MathComps.Infrastructure.Services.Localization;

/// <summary>
/// The competition taxonomy at one moment: the tree of competition nodes and what every language calls each of them.
/// The tree and the names of the competitions the archive carries come from the files shipped with the build. The
/// names of the competitions the site hosts come from <see cref="CompetitionText"/> rows. A registry is immutable,
/// so one read is one consistent answer however long the operation holding it runs.
/// </summary>
public sealed class TaxonomyRegistry
{
    #region Private fields

    /// <summary>
    /// What each language's metadata file says.
    /// </summary>
    private static readonly ImmutableDictionary<Language, PerLocaleMetadata> _files = LoadAllFiles();

    /// <summary>
    /// The hosted competitions' texts, one per node and language.
    /// </summary>
    private readonly ImmutableDictionary<(string Path, Language Language), CompetitionText> _hostedTexts;

    /// <summary>
    /// The paths of the hosted competitions the registry holds texts for, in any language.
    /// </summary>
    private readonly ImmutableHashSet<string> _hostedPaths;

    /// <summary>
    /// What each language says about every node, the files and the hosted texts together.
    /// </summary>
    private readonly ImmutableDictionary<Language, PerLocaleMetadata> _metadata;

    /// <summary>
    /// Every URL name any language gives a node, pointing back at the node it names.
    /// </summary>
    private readonly ImmutableDictionary<string, string> _nodePathsByUrlSlug;

    #endregion

    #region Constructors

    /// <summary>
    /// Builds the registry from the files and the given hosted texts.
    /// </summary>
    /// <param name="hostedTexts">The hosted competitions' texts.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a node is named by both the files and the hosted texts, or when two nodes are given the same URL
    /// name.
    /// </exception>
    public TaxonomyRegistry(IEnumerable<CompetitionText> hostedTexts)
        : this(hostedTexts.ToImmutableDictionary(text => (text.CompetitionPath, text.Language)))
    {
    }

    /// <summary>
    /// Builds the registry from hosted texts already keyed by node and language.
    /// </summary>
    /// <param name="hostedTexts">The hosted competitions' texts.</param>
    private TaxonomyRegistry(ImmutableDictionary<(string Path, Language Language), CompetitionText> hostedTexts)
    {
        // The hosted texts as given
        _hostedTexts = hostedTexts;

        // The nodes those texts name, in any language
        _hostedPaths = [.. hostedTexts.Keys.Select(key => key.Path)];

        // The first hosted text whose node the files name too
        var shadowed = hostedTexts.Keys.FirstOrDefault(key => _files[key.Language].Nodes.ContainsKey(key.Path));

        // A node's names live in one place, so one in both is refused
        if (shadowed != default)
            throw new InvalidOperationException(
                $"The competition '{shadowed.Path}' is named in {shadowed.Language} by both the taxonomy files and "
                + "the database.");

        // The files' nodes with the hosted ones added, per language.
        _metadata = _files.ToImmutableDictionary(
            file => file.Key,
            file => file.Value with
            {
                Nodes = file.Value.Nodes.AddRange(hostedTexts
                    .Where(text => text.Key.Language == file.Key)
                    .Select(text => KeyValuePair.Create(
                        text.Key.Path,
                        new LocalizedNode(
                            text.Value.ShortName, text.Value.FullName, text.Value.UrlSlug, text.Value.Description)))),
            });

        // Every URL name any language gives a node, once per node it names.
        var claims = _metadata.Values
            .SelectMany(metadata => metadata.Nodes)
            .Where(node => node.Value.UrlSlug is { Length: > 0 })
            .Select(node => (UrlSlug: node.Value.UrlSlug!, Path: node.Key))
            .Distinct()
            .ToList();

        // A name two different nodes both claim, which would send one competition's URL to the other.
        var clash = claims.GroupBy(claim => claim.UrlSlug).FirstOrDefault(group => group.Count() > 1);

        // Refuse to build on one, naming every node that claims it so the misconfiguration says what it is.
        if (clash is not null)
            throw new InvalidOperationException(
                $"The URL name '{clash.Key}' is claimed by more than one competition node: " +
                $"{string.Join(", ", clash.Select(claim => claim.Path))}.");

        // Indexed by the name, so resolving one is a lookup.
        _nodePathsByUrlSlug = claims.ToImmutableDictionary(claim => claim.UrlSlug, claim => claim.Path);
    }

    #endregion

    #region Public properties

    /// <summary>
    /// The language-neutral taxonomy structure: the tree of competition nodes and the sort order of each generation.
    /// Loaded from <see cref="ResourcePaths.SharedMetadataFileName"/>, the same for every registry.
    /// </summary>
    public static SharedMetadata Shared { get; } = File.ReadAllText(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ResourcePaths.SharedMetadataFile))
        .FromJson<SharedMetadata>();

    #endregion

    #region Public methods

    /// <summary>
    /// Gets the registry with some hosted competitions' texts set to the given ones. Every text the registry already
    /// holds for those competitions goes, so a competition's texts are replaced whole.
    /// </summary>
    /// <param name="texts">The texts to set, for every language of every competition they name.</param>
    /// <returns>A registry holding the given texts, and every other competition's texts as they were.</returns>
    public TaxonomyRegistry With(IReadOnlyCollection<CompetitionText> texts) =>
        // The other competitions' texts stay, and the given ones take the place of the named competitions' own.
        new(_hostedTexts
            .Where(existing => texts.All(text => text.CompetitionPath != existing.Key.Path))
            .Select(existing => existing.Value)
            .Concat(texts));

    /// <summary>
    /// Whether the taxonomy gives a competition a place: the structure file lists it, or it is a hosted competition
    /// registered directly under a container the structure file leaves to the database.
    /// </summary>
    /// <param name="path">The competition's path.</param>
    /// <returns>True when the competition has a place in the tree.</returns>
    public bool IsPlaced(string path)
    {
        // Listed in the structure file, which places the nodes it carries.
        if (Shared.Node(path) is not null)
            return true;

        // Any other node is placed only by the database, so one it holds no texts for has no place.
        if (!_hostedPaths.Contains(path))
            return false;

        // Where the parent's path ends, at the last separator
        var parentEnd = path.LastIndexOf('-');

        // Registered, so it is placed when the parent is a container the structure file lists with an empty
        // generation, which is what leaves its sittings to the database. A leaf has no room for one, and a
        // container listing its sittings has them all.
        return parentEnd > 0 && Shared.Node(path[..parentEnd]) is { Children.IsEmpty: true };
    }

    /// <summary>
    /// Checks that a draft's competition is somewhere problems can land: every competition its path runs through
    /// must have a place in the taxonomy and a localized name in every language, and the one the path ends at must
    /// run as a sitting rather than carry a generation below it. Returns one <see cref="TaxonomyRegistryIssue"/> per
    /// competition with a gap, so a typo'd or unregistered path is caught up front. An empty list means it all
    /// resolves.
    /// </summary>
    /// <param name="competitionPath"><inheritdoc cref="Competition.Path" path="/summary"/></param>
    /// <returns>The registry-link issues found, or an empty list when everything resolves.</returns>
    public IReadOnlyList<TaxonomyRegistryIssue> ValidateTaxonomyRegistration(string competitionPath) =>
        // Every competition the path runs through, root-down and the one it names last, each reported when the
        // registry doesn't back it. OfType drops the ones that came back clean.
        [.. CompetitionTree.Descend(competitionPath)
            .Select(node => GapAt(node.Path, isTarget: node.Path == competitionPath))
            .OfType<TaxonomyRegistryIssue>()];

    /// <summary>
    /// Gets the localized short name of the competition node a path addresses, at whatever depth it sits: a whole
    /// competition, a category within one, or a round.
    /// </summary>
    /// <param name="language">The language to get the name for.</param>
    /// <param name="path">The node's path.</param>
    /// <returns>The localized short name.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the node is not found.</exception>
    public string GetNodeShortName(Language language, string path) =>
        GetMetadata(language).GetNode(path)?.ShortName
            ?? throw MissingLocalization("competition", path, language);

    /// <summary>
    /// Gets the localized full name of the competition node a path addresses.
    /// </summary>
    /// <param name="language">The language to get the name for.</param>
    /// <param name="path">The node's path.</param>
    /// <returns>The localized full name.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the node is not found.</exception>
    public string GetNodeFullName(Language language, string path) =>
        GetMetadata(language).GetNode(path)?.FullName
            ?? throw MissingLocalization("competition", path, language);

    /// <summary>
    /// Gets what a competition node is called in a URL, in every language.
    /// </summary>
    /// <param name="path">The node's path.</param>
    /// <returns>The URL name in each language.</returns>
    /// <exception cref="InvalidOperationException">Thrown if any language gives the node no URL name.</exception>
    public IReadOnlyDictionary<Language, string> GetNodeUrlSlugs(string path) =>
        InEveryLanguage(path, node => node.UrlSlug, "competition URL name");

    /// <summary>
    /// Finds the competition node one URL name addresses, whichever language it was written in.
    /// </summary>
    /// <remarks>
    /// Language-blind on purpose. A link is pasted between readers who read the site in different languages, and
    /// a name resolved against the reader's own language would refuse one written in somebody else's.
    /// </remarks>
    /// <param name="urlSlug">The URL name to resolve.</param>
    /// <returns>The node's path, or null when no language gives that name to anything.</returns>
    public string? FindNodePathByUrlSlug(string urlSlug) =>
        _nodePathsByUrlSlug.GetValueOrDefault(urlSlug);

    /// <summary>
    /// Gets the description of a competition node in every language (see <see cref="LocalizedNode.Description"/>).
    /// </summary>
    /// <param name="path">The node's path.</param>
    /// <returns>The description in each language, or null when no language describes the node.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown if some language describes the node and another does not.
    /// </exception>
    public IReadOnlyDictionary<Language, string>? GetNodeDescriptions(string path) =>
        // Whether no language describes the node at all
        LocalesMissing(metadata => metadata.GetNode(path) is { Description.Length: > 0 }).Length
            == Enum.GetValues<Language>().Length
            // A node no language describes says nothing beyond its name
            ? null
            // Any other node is described in every language, or the one leaving it out throws
            : InEveryLanguage(path, node => node.Description, "competition description");

    /// <summary>
    /// Gets a formatted season label.
    /// </summary>
    /// <param name="language">The language to get the format for.</param>
    /// <param name="editionNumber">The edition/year number.</param>
    /// <param name="startYear">The start year of the season.</param>
    /// <returns>A formatted season label.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the season format is not found.</exception>
    public string GetSeasonLabel(Language language, int editionNumber, int startYear) =>
        GetMetadata(language).GetSeasonLabel(editionNumber, startYear);

    #endregion

    #region Private Helpers

    /// <summary>
    /// The registry gap at one competition on a draft's path, or null when the registry fully backs it.
    /// </summary>
    /// <param name="path">The competition's path.</param>
    /// <param name="isTarget">Whether the path ends here, i.e. this competition is the one the draft names.</param>
    /// <returns>The gap found, or null when there is none.</returns>
    private TaxonomyRegistryIssue? GapAt(string path, bool isTarget)
    {
        // Whether the taxonomy gives it a place at all.
        var placed = IsPlaced(path);

        // The languages that don't name it.
        var missingLocales = LocalesMissing(metadata => HasBothNames(metadata, path));

        // The one a draft names has to be a sitting: one carrying a generation below it holds the competitions the
        // draft was supposed to pick from. Everything above it is expected to carry one.
        var carriesNestedCompetitions = isTarget && Shared.Node(path)?.Children is { IsDefault: false };

        // Report only on a real gap.
        return !placed || missingLocales.Length > 0 || carriesNestedCompetitions
            ? new TaxonomyRegistryIssue(path, NotPlaced: !placed, missingLocales, carriesNestedCompetitions)
            : null;
    }

    /// <summary>
    /// Reads one of a competition node's texts, such as its URL name, in every language.
    /// </summary>
    /// <param name="path">The node's path.</param>
    /// <param name="select">Picks the text out of what one language says about the node.</param>
    /// <param name="entityType">What the text is called in the error.</param>
    /// <returns>The text in each language.</returns>
    /// <exception cref="InvalidOperationException">Thrown if any language leaves the node or the text out.</exception>
    private Dictionary<Language, string> InEveryLanguage(
        string path, Func<LocalizedNode, string?> select, string entityType) =>
        // Each language's text, throwing on the first language that leaves the node or the text out
        Enum.GetValues<Language>().ToDictionary(
            language => language,
            language => GetMetadata(language).GetNode(path) is { } node && select(node) is { Length: > 0 } value
                ? value
                : throw MissingLocalization(entityType, path, language));

    /// <summary>
    /// Whether a language names a node at all, meaning both names: a reader asks for either one, and an entry
    /// carrying only a short name resolves right up until something reads the full one.
    /// </summary>
    /// <param name="metadata">The language's metadata.</param>
    /// <param name="path">The node's path.</param>
    /// <returns>True when the language carries both names for it.</returns>
    private static bool HasBothNames(PerLocaleMetadata metadata, string path) =>
        // A name the data omits deserializes to null, which no key check would catch.
        metadata.GetNode(path) is { ShortName.Length: > 0, FullName.Length: > 0 };

    /// <summary>
    /// Returns the languages a text is missing from: those whose metadata fails the given presence predicate, plus
    /// any language whose file didn't load at all. Evaluates all of them so the caller sees every gap at once.
    /// </summary>
    /// <param name="isPresent">Predicate returning true when the text is present in a language's metadata.</param>
    /// <returns>The languages where the text is absent, in enum order.</returns>
    private ImmutableArray<Language> LocalesMissing(Func<PerLocaleMetadata, bool> isPresent) =>
        [.. Enum.GetValues<Language>().Where(locale =>
            !(_metadata.TryGetValue(locale, out var metadata) && isPresent(metadata)))];

    /// <summary>
    /// Gets the metadata for a specific language, throwing if not loaded.
    /// </summary>
    /// <param name="language">The language to get the metadata for.</param>
    /// <returns>The metadata for the specified language.</returns>
    private PerLocaleMetadata GetMetadata(Language language) =>
        // The language's metadata, or a throw naming the file that should have held it
        _metadata.TryGetValue(language, out var metadata)
            ? metadata
            : throw new InvalidOperationException(
                $"No metadata loaded for locale '{language}'. " +
                $"Check that metadata.{language.ToString().ToLowerInvariant()}.json exists.");

    /// <summary>
    /// Creates an exception for missing localization data.
    /// </summary>
    /// <param name="entityType">The type of the entity.</param>
    /// <param name="identifier">The identifier of the entity.</param>
    /// <param name="language">The language.</param>
    /// <returns>An exception for missing localization data.</returns>
    private static InvalidOperationException MissingLocalization(
        string entityType,
        string identifier,
        Language language) =>
        new($"Missing localization for {entityType} '{identifier}' in locale '{language}'.");

    /// <summary>
    /// Loads all metadata from per-language JSON files.
    /// </summary>
    /// <returns>The metadata for all languages.</returns>
    private static ImmutableDictionary<Language, PerLocaleMetadata> LoadAllFiles()
    {
        // We'll be loading from this directory
        var directory = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            LocalizationConstants.MetadataDirectory);

        // Fail quickly if directory doesn't exist
        return !Directory.Exists(directory)
            ? throw new InvalidOperationException($"Metadata directory '{directory}' does not exist.")
            // Load all metadata from per-language JSON files
            : Directory.GetFiles(directory, "metadata.*.json")
                // Skip the language-neutral structural file (metadata.shared.json), which is not a language.
                .Where(file => Path.GetFileName(file) != Path.GetFileName(ResourcePaths.SharedMetadataFile))
                // Build a dictionary mapping language to its metadata
                .ToImmutableDictionary(
                    ParseLanguageFromFile,
                    file => File.ReadAllText(file).FromJson<PerLocaleMetadata>());
    }

    /// <summary>
    /// Parses the language from a metadata filename.
    /// </summary>
    /// <param name="filePath">The path to the metadata file.</param>
    /// <returns>The language parsed from the filename.</returns>
    private static Language ParseLanguageFromFile(string filePath)
    {
        // First get metadata.en.json or so (no .json) and then get the language
        var locale = Path.GetFileNameWithoutExtension(filePath).Split('.').Last();

        // Try to parse the language as a Language enum
        return Enum.TryParse<Language>(locale, ignoreCase: true, out var language)
            ? language
            : throw new InvalidOperationException($"Failed to parse language from filename '{filePath}'.");
    }

    #endregion
}
