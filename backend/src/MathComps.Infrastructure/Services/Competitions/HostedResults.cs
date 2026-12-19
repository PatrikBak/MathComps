using System.Globalization;
using MathComps.Domain.Contracts.Competitions;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// What a hosted competition's results are made of: what each grade shows as, what an entry's grades add up to and
/// how a score is written, and the order the rows stand in.
/// </summary>
internal static class HostedResults
{
    /// <summary>
    /// What a graded entry's standing on a problem shows as.
    /// </summary>
    /// <param name="grading">The entry's counted conversations and grade on the problem.</param>
    extension(HostedGrading.ProblemGrading grading)
    {
        /// <summary>
        /// What one graded entry's standing on one problem shows as in the results.
        /// </summary>
        public ResultCellDto Cell =>
            // Nothing written about it inside the window leaves nothing to mark
            grading.Conversations == 0 ? new NoConversationCellDto()
            // A final grade is scored as the mark less half of the help
            : grading.Final is { } final ? new ScoredCellDto(final.Mark - (final.Help / 2m))
            // Anything else waits on the graders
            : new PendingCellDto();

        /// <summary>
        /// The mark and the help of the grade, or null while it is not final.
        /// </summary>
        /// <exception cref="InvalidOperationException">A final grade carries no mark.</exception>
        private (int Mark, int Help)? Final =>
            // Only a final grade counts, and the grading rules give every one of those a mark
            grading.Grade is { IsFinal: true } grade
                ? (grade.Mark ?? throw new InvalidOperationException("A final grade carries no mark."), grade.Help)
                : null;
    }

    /// <summary>
    /// What graded entries' standing on the problems of their rounds shows as.
    /// </summary>
    /// <param name="gradings">Where the graded entries stand on each problem of their rounds.</param>
    extension(HostedGrading.ProblemGradings gradings)
    {
        /// <summary>
        /// One graded entry's cells in the results: one per problem of its round, in the order the round sets them.
        /// </summary>
        /// <param name="entryId">The entry.</param>
        /// <param name="problemIds">The round's problems, in the order the round sets them.</param>
        /// <returns>The entry's cells.</returns>
        public IReadOnlyList<ResultCellDto> CellsOf(Guid entryId, IEnumerable<Guid> problemIds) =>
            // Each problem's standing as it shows
            [.. problemIds.Select(problemId => gradings.Of(entryId, problemId).Cell)];
    }

    /// <summary>
    /// What one graded entry's standing on each problem of its round adds up to.
    /// </summary>
    /// <param name="cells">The entry's cells, one per problem of its round.</param>
    extension(IReadOnlyList<ResultCellDto> cells)
    {
        /// <summary>
        /// How many problems the entry's student wrote about inside their window: every cell with a conversation
        /// behind it, marked or not.
        /// </summary>
        public int ProblemsWrittenAbout =>
            // The cells written about, scored or waiting
            cells.Count(cell => cell switch
            {
                ScoredCellDto or PendingCellDto => true,
                NoConversationCellDto => false,
                _ => throw new ArgumentOutOfRangeException(nameof(cells), cell, "Unknown result cell"),
            });

        /// <summary>
        /// The entry's total: the sum of its scored cells, or null while none is scored.
        /// </summary>
        public decimal? Total =>
            // The scores, summed where there is any
            cells.OfType<ScoredCellDto>().Select(cell => cell.Score).ToList() is { Count: > 0 } scores
                ? scores.Sum()
                : null;

        /// <summary>
        /// Whether the graders are done with the entry: every problem its student wrote about is scored.
        /// </summary>
        public bool IsComplete =>
            // Each cell scored, or never written about
            cells.All(cell => cell switch
            {
                ScoredCellDto or NoConversationCellDto => true,
                PendingCellDto => false,
                _ => throw new ArgumentOutOfRangeException(nameof(cells), cell, "Unknown result cell"),
            });
    }

    /// <summary>
    /// Writes a score the way the site writes it: whole points bare, a half point with its one decimal after a dot.
    /// </summary>
    /// <param name="score">The score.</param>
    /// <returns>The score as text.</returns>
    public static string ScoreText(decimal score) =>
        // At most one decimal, the half points being the only fractions there are
        score.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>
    /// What one graded entry's standing on one problem shows as to the student themselves.
    /// </summary>
    /// <param name="grading">The entry's counted conversations and grade on the problem.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="userId">The student.</param>
    /// <param name="messageCount">
    /// How many messages stand in the conversation about the grade, replies included and deleted ones not.
    /// </param>
    /// <returns>The student's result on the problem.</returns>
    public static ProblemResultDto ResultOf(
        HostedGrading.ProblemGrading grading, Guid problemId, Guid userId, int messageCount) =>
        // Nothing written about it inside the window leaves nothing to mark
        grading.Conversations == 0 ? new NoConversationResultDto()
        // A final grade, with the conversation about it that it opens
        : grading.Final is { } final
            ? new FinalResultDto(
                final.Mark,
                final.Help,
                new GradeConversationDto(HostedGrading.ConversationTargetId(problemId, userId), messageCount))
        // Anything else waits on the graders
        : new PendingResultDto();

    /// <summary>
    /// Puts results rows in the order they stand and gives each its place. The best total comes first, a tie
    /// going to the smaller <see cref="UnplacedRow.FinishedAfter"/>, and rows level on both share a place. Rows
    /// with no total stand after everyone, unplaced and by name.
    /// </summary>
    /// <param name="rows">The rows, in no order.</param>
    /// <returns>The rows in the order they stand, placed.</returns>
    public static IReadOnlyList<ResultRowDto> Place(IReadOnlyList<UnplacedRow> rows)
    {
        // Each row with its total
        var totalled = rows.Select(row => (Row: row, row.Cells.Total)).ToList();

        // Totals first, the best on top and the smaller FinishedAfter on a tie; those with none last; names settle
        // the rest
        var ordered = totalled
            .OrderBy(row => row.Total is null)
            .ThenByDescending(row => row.Total)
            .ThenBy(row => row.Total is null ? TimeSpan.Zero : row.Row.FinishedAfter)
            .ThenBy(row => row.Row.Student.Username is null)
            .ThenBy(row => row.Row.Student.Username, StringComparer.InvariantCultureIgnoreCase)
            .ToList();

        // Each row with a total takes the place of the first row level with it on the total and the finishing time
        return
        [
            .. ordered.Select(row => new ResultRowDto(
                row.Total is null
                    ? null
                    : ordered.FindIndex(other =>
                        other.Total == row.Total && other.Row.FinishedAfter == row.Row.FinishedAfter) + 1,
                row.Row.Student,
                row.Row.IsReader,
                row.Row.Cells)),
        ];
    }

    /// <summary>
    /// One student's row of the results before it is placed.
    /// </summary>
    /// <param name="Student"><inheritdoc cref="ResultRowDto.Student" path="/summary"/></param>
    /// <param name="IsReader"><inheritdoc cref="ResultRowDto.IsReader" path="/summary"/></param>
    /// <param name="Cells"><inheritdoc cref="ResultRowDto.Cells" path="/summary"/></param>
    /// <param name="FinishedAfter">
    /// <inheritdoc cref="HostedGrading.ProblemGradings.FinishedAfter" path="/summary"/>
    /// </param>
    public sealed record UnplacedRow(
        ResultStudentDto Student, bool IsReader, IReadOnlyList<ResultCellDto> Cells, TimeSpan FinishedAfter);
}
