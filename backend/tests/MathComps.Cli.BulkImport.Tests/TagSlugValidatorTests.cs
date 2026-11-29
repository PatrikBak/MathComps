using System.Collections.Immutable;
using MathComps.Cli.BulkImport.Manifest;
using MathComps.Cli.BulkImport.Validation;

namespace MathComps.Cli.BulkImport.Tests;

/// <summary>
/// Tests the warning on a tag slug a draft lists more than once.
/// </summary>
public class TagSlugValidatorTests
{
    /// <summary>
    /// A problem listing each slug once produces no issues.
    /// </summary>
    [Fact]
    public void Distinct_slugs_pass_clean() =>
        Assert.Empty(TagSlugValidator.Check([ProblemWithTags(["algebra", "am-gm-inequality"])]));

    /// <summary>
    /// A slug listed twice is a warning, not a blocking error.
    /// </summary>
    [Fact]
    public void Duplicate_slug_is_a_warning()
    {
        // Validate a problem listing the same slug twice.
        var issues = TagSlugValidator.Check([ProblemWithTags(["algebra", "algebra"])]);

        // The repeat is flagged, but only as advisory, against p1.yaml under the tags rule.
        var issue = Assert.Single(issues);
        Assert.Equal(VerdictSeverity.Warning, issue.Severity);
        Assert.Equal("tags", issue.Rule);
        Assert.Equal("p1.yaml", issue.File);
        Assert.Contains("algebra", issue.Message);
    }

    /// <summary>
    /// Two spellings of one slug, differing in casing and surrounding whitespace, are the same slug listed twice.
    /// </summary>
    [Fact]
    public void Two_spellings_of_one_slug_are_a_duplicate()
    {
        // Validate a problem listing one slug in two spellings.
        var issues = TagSlugValidator.Check([ProblemWithTags(["algebra", "  Algebra  "])]);

        // The repeat is flagged under its canonical spelling.
        var issue = Assert.Single(issues);
        Assert.Equal(VerdictSeverity.Warning, issue.Severity);
        Assert.Contains("'algebra'", issue.Message);
    }

    /// <summary>
    /// A null tags list (no <c>tags:</c> key) is skipped entirely, since there is nothing to validate.
    /// </summary>
    [Fact]
    public void Absent_tags_produce_no_issues() =>
        Assert.Empty(TagSlugValidator.Check([ProblemWithTags(null)]));

    /// <summary>
    /// An explicit empty list (a clear) is valid and produces no issues.
    /// </summary>
    [Fact]
    public void Empty_tags_produce_no_issues() =>
        Assert.Empty(TagSlugValidator.Check([ProblemWithTags([])]));

    /// <summary>
    /// Builds a minimal order-1 problem carrying just the given tags.
    /// </summary>
    /// <param name="tags">The tag slugs, or null for no <c>tags:</c> key.</param>
    /// <returns>The problem to validate.</returns>
    private static ManifestProblem ProblemWithTags(ImmutableArray<string>? tags) =>
        new(1, HasSidecar: true, [], null, tags, Proposal: null, [], []);
}
