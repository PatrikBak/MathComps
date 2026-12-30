using MathComps.Cli.Grading.Runs;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// Tests turning a finished run into its files: what each solution's proposal is made of, what the review holds, and
/// that a run which doesn't add up leaves nothing behind.
/// </summary>
public sealed class ResultsCollectorTests : IDisposable
{
    /// <summary>
    /// The run's places on disk.
    /// </summary>
    private readonly RunSandbox _sandbox = new();

    /// <summary>
    /// Each marked solution gets the mark of the last step which graded it, its ideas with the one about the round
    /// first, and the remarks on its own replies.
    /// </summary>
    [Fact]
    public async Task CollectAsync_writes_each_marked_solution_as_its_last_step_left_it()
    {
        // Collect the run
        await CollectAsync(DemoRun.Summary, DemoRun.Answers);

        // The demo problem's results
        var results = await ReadResultsAsync(DemoRun.Slug);

        // The changed scheme, the run's commit and when it ended, to the second
        Assert.Equal(DemoRun.Changed, results.Scheme);
        Assert.Equal(DemoRun.Commit, results.GitCommit);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_798_400_060), results.FinishedAt);

        // The marked solutions in the order of the problem, the kept one left out
        Assert.Equal([DemoRun.Anna, DemoRun.Boris], results.Proposals.Select(proposal => proposal.EntryId));

        // Anna's second mark, with the examiner's reply noted
        var anna = results.Proposals[0];
        Assert.Equal(4, anna.TheirWork.Single().Points);
        Assert.Equal(new MessageReference(Conversation: 1, Message: 2), anna.Remarks.Single().Message);

        // Anna's ideas, the one about the round first
        Assert.Equal(
            "**About the whole round.** Write the reasons down.\n\nSay why the smaller ones fail.\n\nTry a table.",
            anna.FeedbackIdeas);

        // Boris had one step, no remark and nothing to be told
        var boris = results.Proposals[1];
        Assert.Equal(1, boris.Help.Single().Points);
        Assert.Empty(boris.Remarks);
        Assert.Null(boris.FeedbackIdeas);
    }

    /// <summary>
    /// The review holds the scheme the graders started from, every mark on the way and every request, the ones of the
    /// first grading with the keeper's answer.
    /// </summary>
    [Fact]
    public async Task CollectAsync_reviews_every_step_and_every_request()
    {
        // Collect the run
        await CollectAsync(DemoRun.Summary, DemoRun.Answers);

        // The demo problem's review, Anna's part and Boris's
        var review = await ReadReviewAsync();
        var anna = review.Solutions[0];
        var boris = review.Solutions[1];

        // The scheme to compare the final one with
        Assert.Equal(DemoRun.Started, review.SchemeBefore);

        // Each mark on the way
        Assert.Equal(
            [new GradeStep("grade", Mark: 1, Help: 0), new GradeStep("regrade", Mark: 4, Help: 0)], anna.History);
        Assert.Equal([new GradeStep("grade", Mark: 1, Help: 1)], boris.History);

        // Nobody ruled on what a second grading asked
        Assert.Equal(
            [
                new ReviewRequest("Wrong", "A route is missing", SchemeMark: 1, "It is a route"),
                new ReviewRequest("SaysNothing", "Still nothing on tables", SchemeMark: null, Answer: null),
            ],
            anna.Requests);

        // Boris's only request, turned down
        Assert.Equal(
            [new ReviewRequest("SaysNothing", "Nothing on guesses", SchemeMark: null, "It stays")], boris.Requests);
    }

    /// <summary>
    /// A scheme the run wrote is uploaded, and its judgment calls go to the review. The review names it as the one the
    /// graders started from only where its keeper changed it.
    /// </summary>
    /// <param name="changed">What the keeper changed it to; null when it stayed.</param>
    /// <param name="schemeBefore">What the review compares the final scheme with.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(DemoRun.Changed, "A scheme of the run's own")]
    public async Task CollectAsync_compares_a_written_scheme_only_once_it_changed(string? changed, string? schemeBefore)
    {
        // The run writes the problem's first scheme
        const string written = "A scheme of the run's own";
        var answers = DemoRun.Answers;
        answers["scheme demo"] = new { scheme = written, calls = new[] { "One point, not two" } };

        // The keeper changes the scheme or leaves it
        answers["keeper demo"] = new { answers = new Dictionary<string, string>(), scheme = changed };

        // A summary which names who wrote the scheme
        var entry = DemoRun.Entry with { Scheme = null, Writer = "scheme demo" };
        var summary = new { gitCommit = DemoRun.Commit, problems = new[] { entry }, failed = Array.Empty<string>() };

        // Collect the run
        await CollectAsync(summary, answers);

        // The demo problem's review
        var review = await ReadReviewAsync();

        // The final text goes up, and the calls go to the review
        Assert.Equal(changed ?? written, (await ReadResultsAsync(DemoRun.Slug)).Scheme);
        Assert.Equal(["One point, not two"], review.Calls);

        // The scheme the final one is compared with
        Assert.Equal(schemeBefore, review.SchemeBefore);
    }

    /// <summary>
    /// While the scheme stays, only the new solutions are marked, and the scheme goes up as the run found it.
    /// </summary>
    [Fact]
    public async Task CollectAsync_leaves_an_open_solution_alone_while_the_scheme_stays()
    {
        // The keeper turns Anna's request down, so nothing marks Boris again
        var answers = DemoRun.Answers;
        answers["keeper demo"] = new
        {
            answers = new Dictionary<string, string> { ["aaaaaaaa"] = "It stays" },
            scheme = (string?)null,
        };

        // A summary with Anna's first step alone
        var entry = DemoRun.Entry with
        {
            Steps = new Dictionary<string, string[]> { ["aaaaaaaa"] = ["grade demo aaaaaaaa"] },
            Feedback = new Dictionary<string, string> { ["aaaaaaaa"] = "feedback aaaaaaaa" },
        };
        var summary = new { gitCommit = DemoRun.Commit, problems = new[] { entry }, failed = Array.Empty<string>() };

        // Collect the run
        await CollectAsync(summary, answers);

        // The demo problem's results
        var results = await ReadResultsAsync(DemoRun.Slug);

        // The old scheme goes up
        Assert.Equal(DemoRun.Started, results.Scheme);

        // The review compares the scheme with itself
        Assert.Equal(DemoRun.Started, (await ReadReviewAsync()).SchemeBefore);

        // Only Anna has a proposal
        Assert.Equal([DemoRun.Anna], results.Proposals.Select(proposal => proposal.EntryId));
    }

    /// <summary>
    /// A student's ideas go under the problem they are about, the one about the round under the problem it names.
    /// </summary>
    [Fact]
    public async Task CollectAsync_puts_each_problems_ideas_under_it()
    {
        // A second problem, graded like the first one, with the idea about the round on it
        const string second = "76-mathcomps-demo-2";
        var answers = DemoRun.Answers;
        answers["feedback aaaaaaaa"] = new
        {
            ideas = new Dictionary<string, string[]> { [DemoRun.Slug] = ["One."], [second] = ["Two."] },
            round = new { problem = second, text = "Write the reasons down." },
        };
        answers["feedback bbbbbbbb"] = new
        {
            ideas = new Dictionary<string, string[]> { [DemoRun.Slug] = [], [second] = [] },
            round = (object?)null,
        };
        var summary = new
        {
            gitCommit = DemoRun.Commit,
            problems = new[] { DemoRun.Entry, DemoRun.Entry with { Slug = second } },
            failed = Array.Empty<string>(),
        };

        // Collect the run
        await CollectAsync(summary, answers, DemoRun.Problem, DemoRun.Problem with { Problem = second });

        // Each problem's file holds its own
        Assert.Equal("One.", (await ReadResultsAsync(DemoRun.Slug)).Proposals[0].FeedbackIdeas);
        Assert.Equal(
            "**About the whole round.** Write the reasons down.\n\nTwo.",
            (await ReadResultsAsync(second)).Proposals[0].FeedbackIdeas);
    }

    /// <summary>
    /// A run which doesn't add up is refused whole.
    /// </summary>
    /// <param name="flaw">What is wrong with it.</param>
    /// <param name="refusal">The refusal it gets.</param>
    [Theory]
    [InlineData("an agent never answered", typeof(UnansweredAgentsException))]
    [InlineData("a new solution nobody marked", typeof(UnmarkedSolutionException))]
    [InlineData("a marked solution the problem lacks", typeof(UnknownSolutionCodeException))]
    [InlineData("a round idea on a problem the run didn't mark", typeof(UnplacedRoundIdeaException))]
    [InlineData("an answer of another shape", typeof(AnswerShapeException))]
    [InlineData("a marked solution with no feedback", typeof(MissingFeedbackException))]
    [InlineData("a feedback answer without its problem", typeof(MissingIdeasException))]
    public async Task CollectAsync_writes_nothing_when_the_run_does_not_add_up(string flaw, Type refusal)
    {
        // A sound run to spoil
        var problem = DemoRun.Problem;
        var answers = DemoRun.Answers;
        var entry = DemoRun.Entry;

        // One thing wrong with it
        switch (flaw)
        {
            // The workflow returns nothing but who never answered
            case "an agent never answered":
                break;

            case "a new solution nobody marked":
                var late = problem.Solutions[0] with { EntryId = Guid.Parse("01a30000-0000-7000-8000-0000dddddddd") };
                problem = problem with { Solutions = [.. problem.Solutions, late] };
                break;

            case "a marked solution the problem lacks":
                problem = problem with { Solutions = [problem.Solutions[0], problem.Solutions[2]] };
                break;

            case "a round idea on a problem the run didn't mark":
                answers["feedback aaaaaaaa"] = new
                {
                    ideas = new Dictionary<string, string[]> { [DemoRun.Slug] = [] },
                    round = new { problem = "another", text = "Write the reasons down." },
                };
                break;

            case "a feedback answer without its problem":
                answers["feedback aaaaaaaa"] = new
                {
                    ideas = new Dictionary<string, string[]>(),
                    round = (object?)null,
                };
                break;

            case "an answer of another shape":
                answers["grade demo bbbbbbbb"] = new { proposal = DemoRun.Proposal(own: 1, helped: 0) };
                break;

            case "a marked solution with no feedback":
                entry = entry with { Feedback = new Dictionary<string, string> { ["aaaaaaaa"] = "feedback aaaaaaaa" } };
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(flaw), flaw, "Unknown flaw.");
        }

        // The run as the workflow left it
        object summary = flaw == "an agent never answered"
            ? new { failed = new[] { "feedback bbbbbbbb" } }
            : new { gitCommit = DemoRun.Commit, problems = new[] { entry }, failed = Array.Empty<string>() };

        // The run is refused
        await Assert.ThrowsAsync(refusal, () => CollectAsync(summary, answers, problem));

        // Nothing was written
        Assert.False(Directory.Exists(_sandbox.Run.Results));
        Assert.False(Directory.Exists(_sandbox.Run.Review));
    }

    /// <summary>
    /// The same run collects twice. Results which say something else stay, and keep every other problem of the run out
    /// too.
    /// </summary>
    [Fact]
    public async Task CollectAsync_never_writes_over_other_results()
    {
        // A second problem, graded like the first one
        const string second = "76-mathcomps-demo-2";
        var other = DemoRun.Problem with { Problem = second };
        var answers = DemoRun.Answers;

        // Every reader answers for each problem, with nothing to say
        foreach (var label in new[] { "feedback aaaaaaaa", "feedback bbbbbbbb" })
        {
            answers[label] = new
            {
                ideas = new Dictionary<string, string[]> { [DemoRun.Slug] = [], [second] = [] },
                round = (object?)null,
            };
        }

        // A summary of the run over each problem
        var summary = new
        {
            gitCommit = DemoRun.Commit,
            problems = new[] { DemoRun.Entry, DemoRun.Entry with { Slug = second } },
            failed = Array.Empty<string>(),
        };

        // Where the second problem's results go
        var taken = Path.Combine(_sandbox.Run.Results, $"{second}.json");

        // Somebody's own results there, sound at first and then broken by hand
        foreach (var mine in new[] { /*lang=json,strict*/ "{ \"scheme\": \"Mine.\" }", "{ \"scheme\": \"Mine.\"" })
        {
            // The file as somebody left it
            await RunFolder.WriteAsync(taken, mine);

            // The run is refused
            await Assert.ThrowsAsync<ResultsDifferException>(
                () => CollectAsync(summary, answers, DemoRun.Problem, other));

            // The demo problem's results stay unwritten
            Assert.False(File.Exists(Path.Combine(_sandbox.Run.Results, $"{DemoRun.Slug}.json")));

            // The file in the way is untouched
            Assert.Equal(mine, await File.ReadAllTextAsync(taken));
        }

        // The file out of the way
        File.Delete(taken);

        // The run collects
        await CollectAsync(summary, answers, DemoRun.Problem, other);

        // The same run collects again over its own results
        await CollectAsync(summary, answers, DemoRun.Problem, other);
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // The temporary places
        _sandbox.Dispose();

    /// <summary>
    /// Collects a run over the problems, the demo one when none is given.
    /// </summary>
    /// <param name="summary">What the workflow returned.</param>
    /// <param name="answers">What its agents answered.</param>
    /// <param name="problems">The exported problems.</param>
    /// <returns>The write of the run's files.</returns>
    private Task CollectAsync(
        object summary,
        IReadOnlyDictionary<string, object> answers,
        params ProblemSolutions[] problems) =>
        // With everything the export and the run left
        _sandbox.CollectAsync(summary, answers, problems.Length == 0 ? [DemoRun.Problem] : problems);

    /// <summary>
    /// Reads what was written to be uploaded.
    /// </summary>
    /// <param name="slug">The problem.</param>
    /// <returns>The results.</returns>
    private async Task<PreGradingResults> ReadResultsAsync(string slug) =>
        // Read the way the upload reads it
        PreGradingResults.Parse(await File.ReadAllTextAsync(Path.Combine(_sandbox.Run.Results, $"{slug}.json")));

    /// <summary>
    /// Reads the written review.
    /// </summary>
    /// <returns>The demo problem's review.</returns>
    private async Task<ProblemReview> ReadReviewAsync() =>
        // The demo problem's file
        (await File.ReadAllTextAsync(Path.Combine(_sandbox.Run.Review, $"{DemoRun.Slug}.json")))
            .FromJson<ProblemReview>();
}
