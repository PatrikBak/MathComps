using System.Text.RegularExpressions;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Services.Admin;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// Holds the results of one problem against its solutions: collects everything wrong with them, or turns them into
/// the rows to write.
/// </summary>
public static class PreGradingResultsCheck
{
    /// <summary>
    /// The full mark a problem can earn.
    /// </summary>
    public const int TopMark = 6;

    /// <summary>
    /// Matches a commit's full hash.
    /// </summary>
    private static readonly Regex _fullCommitHash = new(@"^[0-9a-f]{40}\z", RegexOptions.Compiled);

    /// <summary>
    /// Finds everything wrong with the results of one problem, which is what keeps them from being uploaded.
    /// </summary>
    /// <param name="results"><inheritdoc cref="Check" path="/param[@name='results']"/></param>
    /// <param name="problem"><inheritdoc cref="Check" path="/param[@name='problem']"/></param>
    /// <param name="unrendered"><inheritdoc cref="Check" path="/param[@name='unrendered']"/></param>
    /// <returns>Every reason not to upload them, none when they are fit.</returns>
    public static IReadOnlyList<UploadRefusal> FindRefusals(
        PreGradingResults results, ProblemSolutions problem, IReadOnlyList<UnrenderedText> unrendered) =>
        // The same check the upload runs, its rows left unused
        Check(results, problem, unrendered) switch
        {
            // What each outcome of the check refuses
            RejectedResults rejected => rejected.Refusals,
            AcceptedResults => [],

            // A new case is a bug here
            var checkedResults =>
                throw new ArgumentOutOfRangeException(nameof(results), checkedResults, "Unknown check result."),
        };

    /// <summary>
    /// Checks the results of one problem.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <param name="problem">The problem's finished solutions, their messages numbered.</param>
    /// <param name="unrendered">The texts of the results which the site cannot draw.</param>
    /// <returns>The rows to write, or every reason not to write any.</returns>
    internal static CheckedResults Check(
        PreGradingResults results, ProblemSolutions problem, IReadOnlyList<UnrenderedText> unrendered)
    {
        // Everything found wrong so far.
        var refusals = new List<UploadRefusal>();

        // The run has to name one commit.
        if (!_fullCommitHash.IsMatch(results.GitCommit))
            refusals.Add(new CommitNotFullHash(results.GitCommit));

        // A scheme has to say something.
        CheckText(results.Scheme, "scheme", refusals);

        // The run's row, which every proposal hangs off.
        var preGrading = new PreGrading
        {
            ProblemId = problem.ProblemId,
            Scheme = results.Scheme,
            GitCommit = results.GitCommit,
            // The database keeps instants in UTC only
            FinishedAt = results.FinishedAt.ToUniversalTime(),
        };

        // The problem's solutions by entry.
        var solutions = problem.Solutions.ToDictionary(solution => solution.EntryId);

        // The entries a proposal has been read for.
        var proposed = new HashSet<Guid>();

        // Each proposal as its row and its short form.
        var proposals = new List<(GradeProposal Row, UploadedProposal Uploaded)>();

        // Read the proposals in the order given.
        foreach (var proposal in results.Proposals)
        {
            // A proposal needs a solution to be about.
            if (!solutions.TryGetValue(proposal.EntryId, out var solution))
                refusals.Add(new NoSuchSolution(proposal.EntryId));

            // One proposal per solution.
            else if (!proposed.Add(proposal.EntryId))
                refusals.Add(new RepeatedSolution(NameOf(solution)));

            // Its own contents are checked against what the solution holds
            else
                proposals.Add(CheckProposal(proposal, preGrading.Id, solution, refusals));
        }

        // Every text has to render.
        refusals.AddRange(unrendered.Select(text => new TextWontRender(PlaceOf(text, solutions), text.Reason)));

        // Anything wrong keeps the whole problem out.
        return refusals.Count > 0
            ? new RejectedResults(refusals)
            : new AcceptedResults(
                preGrading,
                [.. proposals.Select(proposal => proposal.Row)],
                [.. proposals.Select(proposal => proposal.Uploaded)]);
    }

    /// <summary>
    /// Checks one proposal and builds its row.
    /// </summary>
    /// <param name="proposal">The proposal.</param>
    /// <param name="preGradingId">The run's row.</param>
    /// <param name="solution">The solution it is about.</param>
    /// <param name="refusals">Where what is wrong with it goes.</param>
    /// <returns>The row, with its lines and remarks, and the proposal in short.</returns>
    private static (GradeProposal Row, UploadedProposal Uploaded) CheckProposal(
        GradeProposalResult proposal, Guid preGradingId, StudentSolution solution, List<UploadRefusal> refusals)
    {
        // What every place in the proposal starts with.
        var name = NameOf(solution);

        // The summary has to say something.
        CheckText(proposal.Summary, $"{name} summary", refusals);

        // A decision left to the grader, when there, has to say what it is.
        if (proposal.NeedsDecision is not null)
            CheckText(proposal.NeedsDecision, $"{name} needsDecision", refusals);

        // And so do feedback ideas that are there.
        if (proposal.FeedbackIdeas is not null)
            CheckText(proposal.FeedbackIdeas, $"{name} feedbackIdeas", refusals);

        // The proposal's row.
        var row = new GradeProposal
        {
            PreGradingId = preGradingId,
            EntryId = proposal.EntryId,
            Summary = proposal.Summary,
            NeedsDecision = proposal.NeedsDecision,
            FeedbackIdeas = proposal.FeedbackIdeas,
        };

        // Every line in the order the proposal keeps them, under one numbering.
        List<ResultLine> lines =
        [
            .. proposal.TheirWork.Select((point, index) => new ResultLine(
                GradeProposalPointKind.TheirWork, point.Points, point.Text, point.Messages, $"theirWork[{index}]")),
            .. proposal.Help.Select((point, index) => new ResultLine(
                GradeProposalPointKind.Help, point.Points, point.Text, point.Messages, $"help[{index}]")),
            .. proposal.Missing.Select((missing, index) => new ResultLine(
                GradeProposalPointKind.Missing, Points: null, missing.Text, missing.Messages, $"missing[{index}]")),
        ];

        // The solution's messages by the numbers the results name them with.
        var messages = solution.Conversations
            .SelectMany(conversation => conversation.Messages.Select(message =>
                (Reference: new MessageReference(conversation.Number, message.Number), Message: message)))
            .ToDictionary(numbered => numbered.Reference, numbered => numbered.Message);

        // The least a line that scores can be worth.
        const int fewestPoints = 1;

        // Check each line and keep its row.
        foreach (var (position, line) in lines.Index())
        {
            // Where the line is.
            var place = $"{name} {line.Path}";

            // A line says what it is about.
            CheckText(line.Text, $"{place}.text", refusals);

            // A line that scores is worth something.
            if (line.Points < fewestPoints)
                refusals.Add(new PointsBelowOne(place, line.Points.Value));

            // A line rests on at least one message.
            if (line.Messages.Count == 0)
                refusals.Add(new NoMessage(place));

            // The line's row.
            var point = new GradeProposalPoint
            {
                ProposalId = row.Id,
                Position = position,
                Kind = line.Kind,
                Points = line.Points,
                Text = line.Text,
            };

            // Each message it names once, however often it names it.
            foreach (var reference in line.Messages.Distinct())
            {
                // The message has to be one of the solution's.
                if (messages.TryGetValue(reference, out var message))
                    point.Turns.Add(new GradeProposalPointTurn { PointId = point.Id, TurnId = message.TurnId });

                // A number that leads nowhere
                else
                    refusals.Add(new NoSuchMessage(place, reference));
            }

            // Keep the line.
            row.Points.Add(point);
        }

        // What the lines that score add up to.
        var mark = lines.Sum(line => line.Points ?? 0);

        // No solution is worth more than the full mark.
        if (mark > TopMark)
            refusals.Add(new PastTopMark(name, mark));

        // Check each remark and keep its row.
        foreach (var (index, remark) in proposal.Remarks.Index())
            CheckRemark(remark, $"{name} remarks[{index}]", row, messages, refusals);

        // The row with the proposal in short.
        return (row, new UploadedProposal(
            proposal.EntryId,
            solution.Student,
            mark,
            proposal.Help.Sum(point => point.Points),
            proposal.NeedsDecision,
            proposal.Remarks.Count));
    }

    /// <summary>
    /// Checks one remark, and adds its row to the proposal when nothing is wrong with what it points at.
    /// </summary>
    /// <param name="remark">The remark.</param>
    /// <param name="place">Where the remark is.</param>
    /// <param name="proposal">The proposal's row.</param>
    /// <param name="messages">The solution's messages by their numbers.</param>
    /// <param name="refusals">Where what is wrong with it goes.</param>
    private static void CheckRemark(
        GradeRemarkResult remark,
        string place,
        GradeProposal proposal,
        Dictionary<MessageReference, SolutionMessage> messages,
        List<UploadRefusal> refusals)
    {
        // A remark says what went wrong.
        CheckText(remark.Text, $"{place}.text", refusals);

        // The category that goes by exactly this name, none where nobody knows it.
        var category = Enum.GetValues<DefenseReportCategory>()
            .Cast<DefenseReportCategory?>()
            .FirstOrDefault(known => known.ToString() == remark.Category);

        // A name nobody knows.
        if (category is null)
            refusals.Add(new UnknownCategory(place, remark.Category));

        // A remark is about something that went wrong.
        else if (!category.Value.NamesAFailure)
            refusals.Add(new PraiseRemark(place));

        // The message has to be one of the solution's.
        if (!messages.TryGetValue(remark.Message, out var message))
            refusals.Add(new NoSuchMessage(place, remark.Message));

        // And the examiner's own.
        else if (message.Role != TranscriptRole.Examiner)
            refusals.Add(new RemarkOffReply(place, remark.Message));

        // A remark on a reply, filed under a known category
        else if (category is { } filed)
            proposal.Remarks.Add(new GradeProposalRemark
            {
                ProposalId = proposal.Id,
                TurnId = message.TurnId,
                Category = filed,
                Text = remark.Text,
            });
    }

    /// <summary>
    /// Refuses a text that says nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="place">Where the text is.</param>
    /// <param name="refusals">Where the refusal goes.</param>
    private static void CheckText(string text, string place, List<UploadRefusal> refusals)
    {
        // Blank says nothing
        if (string.IsNullOrWhiteSpace(text))
            refusals.Add(new BlankText(place));
    }

    /// <summary>
    /// Names a text the site cannot draw in a refusal.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="solutions">The problem's solutions by entry.</param>
    /// <returns>The path to the text, behind its solution where it is in a proposal.</returns>
    private static string PlaceOf(UnrenderedText text, Dictionary<Guid, StudentSolution> solutions)
    {
        // The scheme belongs to no solution
        if (text.EntryId is not { } entryId)
            return text.Field;

        // An entry with no solution of the problem goes by its id
        var name = solutions.TryGetValue(entryId, out var solution) ? NameOf(solution) : entryId.ToString();

        // The same shape as every other place in a proposal
        return $"{name} {text.Field}";
    }

    /// <summary>
    /// Names a solution in a refusal.
    /// </summary>
    /// <param name="solution">The solution.</param>
    /// <returns>The student's username, or the entry where there is none.</returns>
    private static string NameOf(StudentSolution solution) =>
        // The username reads best
        solution.Student ?? solution.EntryId.ToString();

    /// <summary>
    /// One line of a proposal as the results give it.
    /// </summary>
    /// <param name="Kind"><inheritdoc cref="GradeProposalPoint.Kind" path="/summary"/></param>
    /// <param name="Points"><inheritdoc cref="GradeProposalPoint.Points" path="/summary"/></param>
    /// <param name="Text"><inheritdoc cref="GradeProposalPoint.Text" path="/summary"/></param>
    /// <param name="Messages">The messages it rests on.</param>
    /// <param name="Path">The line's path inside its proposal.</param>
    private sealed record ResultLine(
        GradeProposalPointKind Kind,
        int? Points,
        string Text,
        IReadOnlyList<MessageReference> Messages,
        string Path);
}
