using System.Collections.Immutable;
using MathComps.Domain.Contracts.Helpers;

namespace MathComps.Domain.Contracts.ProblemQuery;

/// <summary>
/// A single problem presented to the UI.
/// </summary>
/// <param name="Id">The problem's stable identifier.</param>
/// <param name="Slug">URL-safe unique identifier for the problem.</param>
/// <param name="StatementMarkdown">Problem statement as a Markdown+TeX string, in the requested language
/// where a translation exists and in the original otherwise.</param>
/// <param name="SolutionMarkdown">Problem solution as a Markdown+TeX string, in the requested language where a
/// translation exists and in the original otherwise. Null when the problem has no solution in Markdown, or while its
/// round holds its solutions back.</param>
/// <param name="Source"><inheritdoc cref="ProblemSource" path="/summary"/></param>
/// <param name="Tags">Associated tags with type categorization.</param>
/// <param name="Authors">Associated authors.</param>
/// <param name="SimilarProblems">Recommended similar problems and their similarity scores.</param>
/// <param name="Liked">Whether the current user has liked this problem.</param>
/// <param name="Marked">Whether the current user has marked this problem.</param>
/// <param name="LikeCount">Total number of likes for this problem.</param>
/// <param name="CommentCount">Total number of comments for this problem.</param>
/// <param name="ListContentIds">Content IDs of the user's lists that contain this problem. Empty for anonymous users.</param>
/// <param name="IsArguable">Whether a student may argue the problem with the examiner.</param>
public record ProblemDto(
    Guid Id,
    string Slug,
    string StatementMarkdown,
    string? SolutionMarkdown,
    ProblemSource Source,
    ImmutableList<TagDto> Tags,
    ImmutableList<LabeledSlug> Authors,
    ImmutableList<SimilarProblemDto> SimilarProblems,
    bool Liked,
    bool Marked,
    int LikeCount,
    int CommentCount,
    ImmutableList<string> ListContentIds,
    bool IsArguable
);
