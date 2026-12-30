using System.Text.Json;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Cli.Workflows;
using MathComps.Shared.Extensions;
using MathComps.Shared.Io;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// Puts a finished run's answers together into the results to upload and the review beside them.
/// </summary>
/// <param name="run">The run's folder.</param>
/// <param name="answers">Every agent's answer by its label.</param>
/// <param name="finishedAt">When the run ended.</param>
public sealed class ResultsCollector(
    RunFolder run, IReadOnlyDictionary<string, JsonElement> answers, DateTimeOffset finishedAt)
{
    /// <summary>
    /// Writes the files of every problem of a finished run, or none at all.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="runId">The workflow run's id.</param>
    /// <param name="projectsFolder">Where Claude Code keeps its sessions.</param>
    /// <returns>The slugs of the problems written.</returns>
    /// <exception cref="WorkflowRunNotFoundException">No run goes by the id.</exception>
    /// <exception cref="RunRefusedException">
    /// The run can't be put together, or other results are in its way.
    /// </exception>
    public static async Task<IReadOnlyList<string>> CollectAsync(RunFolder run, string runId, string projectsFolder)
    {
        // The run as Claude Code left it
        var workflow = await WorkflowRun.FindAsync(runId, projectsFolder);

        // What the workflow's script returned
        var summary = SummaryOf(workflow);

        // When the run ended, to the second
        var finishedAt = workflow.FinishedAt.AddTicks(-(workflow.FinishedAt.Ticks % TimeSpan.TicksPerSecond));

        // Everything the agents said
        var collector = new ResultsCollector(run, await workflow.ReadAnswersAsync(), finishedAt);

        // The exported problems by their slugs
        var problems = (await run.ReadProblemsAsync()).ToDictionary(problem => problem.Problem);

        // A round idea has to land under a problem the run marked for that student
        collector.RequirePlacedRoundIdeas(summary);

        // Every problem is put together before anything is written
        var assembled = await summary.Problems
            .ToAsyncEnumerable()
            .Select(async (PreGradedProblem entry, CancellationToken _) =>
                // A problem of the run has to be one of the exported ones
                problems.TryGetValue(entry.Slug, out var problem)
                    ? await collector.AssembleAsync(problem, entry, summary.GitCommit)
                    : throw new UnknownProblemException([entry.Slug], run.Problems))
            .ToListAsync();

        // Each problem's two files
        var files = assembled
            .Select(problem => (
                Results: (
                    Path: Path.Combine(run.Results, $"{problem.Results.Problem}.json"),
                    Json: problem.Results.ToJson()),
                Review: (
                    Path: Path.Combine(run.Review, $"{problem.Review.Problem}.json"),
                    Json: problem.Review.ToJson())))
            .ToList();

        // Other results on disk may hold somebody's edits
        var taken = files
            .Where(problem => FileUtilities.HoldsOtherJson(problem.Results.Path, problem.Results.Json))
            .Select(problem => problem.Results.Path)
            .ToList();

        // Somebody's results are never written over
        if (taken.Count > 0)
            throw new ResultsDifferException(taken);

        // Write every problem's files
        foreach (var (results, review) in files)
        {
            // What gets uploaded
            await RunFolder.WriteAsync(results.Path, results.Json);

            // The review beside the results
            await RunFolder.WriteAsync(review.Path, review.Json);
        }

        // What was written
        return [.. assembled.Select(problem => problem.Results.Problem)];
    }

    /// <summary>
    /// Reads what the workflow returned.
    /// </summary>
    /// <param name="workflow">The run.</param>
    /// <returns>The summary of a run every agent of which answered.</returns>
    /// <exception cref="RunWithoutResultException">The run returned nothing.</exception>
    /// <exception cref="UnansweredAgentsException">An agent never answered.</exception>
    /// <exception cref="AnswerShapeException">What the workflow returned has another shape.</exception>
    private static PreGradeSummary SummaryOf(WorkflowRun workflow)
    {
        // A run which broke has nothing to collect
        if (workflow.Result is not { } result)
            throw new RunWithoutResultException(workflow.Error ?? workflow.Status);

        // A run with a gap returns only who never answered
        var failed = result.TryGetProperty("failed", out var labels)
            ? labels.EnumerateArray().Select(label => label.GetString()).ToList()
            : [];

        // A run with agents still to answer isn't collected
        if (failed.Count > 0)
            throw new UnansweredAgentsException(failed);

        // Every agent answered
        return Read<PreGradeSummary>(result, "what the workflow returned");
    }

    /// <summary>
    /// Refuses a round idea under a problem the run didn't mark for the student, since it would get lost.
    /// </summary>
    /// <param name="summary">The run's summary.</param>
    /// <exception cref="UnplacedRoundIdeaException">Such an idea exists.</exception>
    private void RequirePlacedRoundIdeas(PreGradeSummary summary)
    {
        // Every marked problem, under the agent which has its feedback
        var marked = summary.Problems
            .SelectMany(problem => problem.Feedback.Values.Select(label => (Label: label, problem.Slug)))
            .ToHashSet();

        // An agent's idea about the round has to sit on a problem marked under that agent
        var lost = marked
            .Select(solution => solution.Label)
            .Distinct()
            .Where(label => AnswerOf<FeedbackAnswer>(label).Round is { } idea
                && !marked.Contains((label, idea.Problem)))
            .ToList();

        // A lost idea stops the collect
        if (lost.Count > 0)
            throw new UnplacedRoundIdeaException(lost);
    }

    /// <summary>
    /// Puts one problem's answers together.
    /// </summary>
    /// <param name="problem">The exported problem.</param>
    /// <param name="entry">The problem in the run's summary.</param>
    /// <param name="gitCommit">The commit the run worked from.</param>
    /// <returns>The problem's results and its review.</returns>
    /// <exception cref="RunRefusedException">The answers don't make up the problem's files.</exception>
    private async Task<(PreGradingResults Results, ProblemReview Review)> AssembleAsync(
        ProblemSolutions problem, PreGradedProblem entry, string gitCommit)
    {
        // The scheme was there already, or an agent wrote it
        if ((entry.Scheme is null) == (entry.Writer is null))
            throw new SchemeWriterMismatchException(entry.Slug);

        // What the scheme's writer answered, where the run had one
        var writer = entry.Writer is { } label ? AnswerOf<SchemeAnswer>(label) : null;

        // What the keeper answered, where something was asked
        var ruling = entry.Ruling is { } keeper ? AnswerOf<KeeperAnswer>(keeper) : null;

        // The scheme the graders started from
        var started = (writer?.Scheme ?? await ReadSchemeCopyAsync(entry)).Trim();

        // The solutions of the problem by the names the agents know them by
        var solutions = problem.Solutions.ToDictionary(solution => SolutionCode.Of(solution.EntryId));

        // Marked solutions the problem file doesn't hold
        var unknown = entry.Steps.Keys.Except(solutions.Keys).ToList();

        // The files changed under the run
        if (unknown.Count > 0)
            throw new UnknownSolutionCodeException(entry.Slug, unknown);

        // Every solution with no suggestion yet gets its first one from this run
        var skipped = solutions
            .Where(solution => solution.Value.Suggestion is null && !entry.Steps.ContainsKey(solution.Key))
            .Select(solution => solution.Key)
            .ToList();

        // A run which skipped a new solution isn't collected
        if (skipped.Count > 0)
            throw new UnmarkedSolutionException(entry.Slug, skipped);

        // What the examiner's readers noted, on whichever solution
        var remarks = entry.Remarks.SelectMany(reader => AnswerOf<ExaminerAnswer>(reader).Remarks).ToList();

        // The marked solutions in the order of the problem file
        var marked = problem.Solutions
            .Select(solution => (Code: SolutionCode.Of(solution.EntryId), solution.EntryId))
            .Where(solution => entry.Steps.ContainsKey(solution.Code))
            .ToList();

        // Each marked solution's proposal, as its last step left it
        var proposals = marked
            .Select(solution => Proposal(entry, solution.Code, solution.EntryId, remarks))
            .ToList();

        // How each marked solution got to its mark
        var reviews = marked
            .Select(solution => Review(entry, solution.Code, solution.EntryId, ruling))
            .ToList();

        // The scheme the final marks follow
        var finalScheme = ruling?.Scheme?.Trim() ?? started;

        // A scheme the run wrote and left alone has nothing to be compared with
        var schemeBefore = writer is not null && ruling?.Scheme is null ? null : started;

        // Both files
        return (
            new PreGradingResults(entry.Slug, gitCommit, finishedAt, finalScheme, proposals),
            new ProblemReview(entry.Slug, schemeBefore, writer?.Calls ?? [], reviews));
    }

    /// <summary>
    /// Puts together the proposal for one solution.
    /// </summary>
    /// <param name="entry">The problem in the run's summary.</param>
    /// <param name="code">The solution's code.</param>
    /// <param name="entryId">The solution's entry.</param>
    /// <param name="remarks">What was noted about the examiner on the problem.</param>
    /// <returns>The proposal as the upload takes it.</returns>
    /// <exception cref="RunRefusedException">
    /// An answer the proposal needs, or a part of it, is missing or has another shape.
    /// </exception>
    private GradeProposalResult Proposal(
        PreGradedProblem entry, string code, Guid entryId, IReadOnlyList<ExaminerRemark> remarks)
    {
        // The last step has the final word
        var proposal = AnswerOf<GradeAnswer>(entry.Steps[code][^1]).Proposal;

        // What to tell the student comes from the reader of their whole round
        if (!entry.Feedback.TryGetValue(code, out var reader))
            throw new MissingFeedbackException(entry.Slug, code);

        // What that reader answered
        var feedback = AnswerOf<FeedbackAnswer>(reader);

        // The idea about the round goes first, where this is its problem
        const string roundIdeaOpening = "**About the whole round.**";
        string[] roundIdea = feedback.Round is { } round && round.Problem == entry.Slug
            ? [$"{roundIdeaOpening} {round.Text}"]
            : [];

        // The reader says something of every problem it was asked about, if only that there is nothing
        if (!feedback.Ideas.TryGetValue(entry.Slug, out var own))
            throw new MissingIdeasException(entry.Slug, reader);

        // Then the ideas about the problem itself
        string[] ideas = [.. roundIdea, .. own];

        // The grader's proposal with the other agents' remarks and ideas
        return new GradeProposalResult(
            entryId,
            proposal.Summary,
            proposal.TheirWork,
            proposal.Help,
            proposal.Missing,
            [
                .. remarks
                    .Where(remark => remark.Solution == code)
                    .Select(remark => new GradeRemarkResult(remark.Message, remark.Category, remark.Text)),
            ],
            proposal.NeedsDecision,
            ideas.Length == 0 ? null : ideas.ToJoinedString("\n\n"));
    }

    /// <summary>
    /// Tells how one solution got to its mark.
    /// </summary>
    /// <param name="entry">The problem in the run's summary.</param>
    /// <param name="code">The solution's code.</param>
    /// <param name="entryId">The solution's entry.</param>
    /// <param name="ruling">What the scheme's keeper answered; null when nothing was asked.</param>
    /// <returns>The solution's part of the review.</returns>
    private SolutionReview Review(PreGradedProblem entry, string code, Guid entryId, KeeperAnswer? ruling)
    {
        // Each step which graded the solution, with what it answered
        var steps = entry.Steps[code]
            .Select(label => (Step: label.Split(' ')[0], Answer: AnswerOf<GradeAnswer>(label)))
            .ToList();

        // The mark after each step
        var history = steps
            .Select(step =>
            {
                // The points the examiner's help earned
                var help = step.Answer.Proposal.Help.Sum(point => point.Points);

                // The whole mark, help included
                var mark = step.Answer.Proposal.TheirWork.Sum(point => point.Points) + help;

                // What the step came to
                return new GradeStep(step.Step, mark, help);
            })
            .ToList();

        // What was asked on the way. Only the requests of the first grading are ruled on
        const string firstStep = "grade";
        var requests = steps
            .Where(step => step.Answer.Request is not null)
            .Select(step => new ReviewRequest(
                step.Answer.Request!.Kind,
                step.Answer.Request.Why,
                step.Answer.Request.SchemeMark,
                step.Step == firstStep ? ruling?.Answers.GetValueOrDefault(code) : null))
            .ToList();

        // The solution's story
        return new SolutionReview(entryId, history, requests);
    }

    /// <summary>
    /// Reads the copy of the scheme the run was started with.
    /// </summary>
    /// <param name="entry">The problem in the run's summary.</param>
    /// <returns>The copy's text.</returns>
    /// <exception cref="MissingRunFileException">The copy isn't there.</exception>
    private async Task<string> ReadSchemeCopyAsync(PreGradedProblem entry)
    {
        // Where the agents read the copy from
        var path = Path.Combine(run.Reading, entry.Slug, $"{entry.Scheme}.md");

        // Without the copy nobody knows what the marks follow
        return File.Exists(path)
            ? await File.ReadAllTextAsync(path)
            : throw new MissingRunFileException(path);
    }

    /// <summary>
    /// Reads the answer under one label.
    /// </summary>
    /// <typeparam name="TAnswer">The shape the answer has.</typeparam>
    /// <param name="label">The agent's label.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="MissingAnswerException">No answer is under the label.</exception>
    /// <exception cref="AnswerShapeException">The answer has another shape.</exception>
    private TAnswer AnswerOf<TAnswer>(string label) =>
        // The journal should hold every answer the summary names
        answers.TryGetValue(label, out var answer)
            ? Read<TAnswer>(answer, label)
            : throw new MissingAnswerException(label);

    /// <summary>
    /// Reads a piece of what a run left, held to its exact shape.
    /// </summary>
    /// <typeparam name="T">The shape.</typeparam>
    /// <param name="json">The piece.</param>
    /// <param name="source">What it is, as a refusal names it.</param>
    /// <returns>The value.</returns>
    /// <exception cref="AnswerShapeException">The piece has another shape.</exception>
    private static T Read<T>(JsonElement json, string source)
    {
        try
        {
            // The piece, held to the shape
            return json.GetRawText().FromStrictJson<T>();
        }
        catch (JsonException exception)
        {
            // The workflow and the tool have drifted apart, so name the piece and the place in it
            throw new AnswerShapeException(source, exception.Message);
        }
    }
}
