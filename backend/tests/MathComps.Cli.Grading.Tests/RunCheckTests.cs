using MathComps.Cli.Grading.Runs;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// Tests the offline check of a run's results: it lets a sound run through and names whatever a grader or the upload
/// would stop at, one fault at a time.
/// </summary>
public sealed class RunCheckTests : IDisposable
{
    /// <summary>
    /// Changes which each make one thing wrong with the results of the demo run.
    /// </summary>
    private static readonly Dictionary<string, Func<PreGradingResults, PreGradingResults>> _faults = new()
    {
        ["a lost point with nothing missing"] = results => ChangeFirst(
            results, proposal => proposal with { Missing = [] }),

        ["a message number"] = results => ChangeFirst(
            results, proposal => proposal with { Summary = "See message 3 for it." }),

        ["a message number in more words"] = results => ChangeFirst(
            results, proposal => proposal with { NeedsDecision = "Could be 3, by msg. no. 1." }),

        ["a number sign"] = results => ChangeFirst(
            results,
            proposal => proposal with
            {
                Missing = [new("As in #2.", [new MessageReference(Conversation: 1, Message: 1)])],
            }),

        ["the code of a solution"] = results => ChangeFirst(
            results, proposal => proposal with { FeedbackIdeas = "Do it as in cccccccc." }),

        ["the code of a solution in the scheme"] = results => results with { Scheme = "1 for what bbbbbbbb did" },

        ["a text the site can't draw"] = results => ChangeFirst(
            results, proposal => proposal with { Summary = @"Uses $\foo$." }),

        ["a message number in their work"] = results => ChangeFirst(
            results,
            proposal => proposal with { TheirWork = [proposal.TheirWork[0] with { Text = "Said in message 1." }] }),

        ["a message number in a remark"] = results => ChangeFirst(
            results,
            proposal => proposal with { Remarks = [proposal.Remarks[0] with { Text = "As in message 1." }] }),

        ["a message number in the help"] = results => results with
        {
            Proposals =
            [
                results.Proposals[0],
                results.Proposals[1] with { Help = [results.Proposals[1].Help[0] with { Text = "See reply 1." }] },
            ],
        },

        ["a commit which is no hash"] = results => results with { GitCommit = "abc" },

        ["a marked solution with no proposal"] = results => results with { Proposals = [results.Proposals[0]] },
    };

    /// <summary>
    /// The run's places on disk.
    /// </summary>
    private readonly RunSandbox _sandbox = new();

    /// <summary>
    /// What a run collects passes, and so does a full mark with nothing missing under a trial's commit.
    /// </summary>
    [Fact]
    public async Task CheckAsync_lets_sound_results_through()
    {
        // The collected run
        var results = await CollectAsync();

        // The collected results pass
        Assert.Empty(await CheckAsync());

        // A full mark has nothing to miss, and a trial has no commit to name
        await WriteResultsAsync(ChangeFirst(
            results,
            proposal => proposal with
            {
                TheirWork = [new(Points: 6, "All", [new(Conversation: 1, Message: 1)])],
                Missing = [],
            }) with
        {
            GitCommit = RunCommit.Trial,
        });

        // The full mark passes too
        Assert.Empty(await CheckAsync());
    }

    /// <summary>
    /// One thing wrong is one fault.
    /// </summary>
    /// <param name="fault">What is wrong.</param>
    [Theory]
    [InlineData("a lost point with nothing missing")]
    [InlineData("a message number")]
    [InlineData("a message number in more words")]
    [InlineData("a number sign")]
    [InlineData("the code of a solution")]
    [InlineData("the code of a solution in the scheme")]
    [InlineData("a text the site can't draw")]
    [InlineData("a message number in their work")]
    [InlineData("a message number in a remark")]
    [InlineData("a message number in the help")]
    [InlineData("a commit which is no hash")]
    [InlineData("a marked solution with no proposal")]
    public async Task CheckAsync_names_the_fault(string fault)
    {
        // The collected run with one thing spoiled
        await WriteResultsAsync(_faults[fault](await CollectAsync()));

        // One fault is found
        Assert.Single(await CheckAsync());
    }

    /// <summary>
    /// A text may not name a solution of any problem of the round, since a student's feedback is written from all of
    /// them.
    /// </summary>
    [Fact]
    public async Task CheckAsync_names_the_code_of_a_solution_on_another_problem()
    {
        // The collected run
        var results = await CollectAsync();

        // Another problem of the round, exported beside the first
        var other = DemoRun.Problem.Solutions[0] with { EntryId = Guid.Parse("01a30000-0000-7000-8000-0000eeeeeeee") };
        await _sandbox.ExportAsync(DemoRun.Problem with { Problem = "76-mathcomps-demo-2", Solutions = [other] });

        // A text names the solution over there
        await WriteResultsAsync(ChangeFirst(results, proposal => proposal with { Summary = "As eeeeeeee did." }));

        // The check finds the name
        Assert.Single(await CheckAsync());
    }

    /// <summary>
    /// A folder with no results is no pass.
    /// </summary>
    [Fact]
    public async Task CheckAsync_refuses_to_check_nothing()
    {
        // Problems, and nothing collected over them
        await _sandbox.ExportAsync(DemoRun.Problem);

        // Refused
        await Assert.ThrowsAsync<NoResultsException>(CheckAsync);
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // The temporary places
        _sandbox.Dispose();

    /// <summary>
    /// Changes the first proposal of some results.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <param name="change">The change.</param>
    /// <returns>The changed results.</returns>
    private static PreGradingResults ChangeFirst(
        PreGradingResults results, Func<GradeProposalResult, GradeProposalResult> change) =>
        // The first proposal changed, the others as they were
        results with { Proposals = [change(results.Proposals[0]), .. results.Proposals.Skip(1)] };

    /// <summary>
    /// Collects the demo run.
    /// </summary>
    /// <returns>Its results.</returns>
    private async Task<PreGradingResults> CollectAsync()
    {
        // What the export and the run left, collected
        await _sandbox.CollectAsync(DemoRun.Summary, DemoRun.Answers, DemoRun.Problem);

        // As written
        return PreGradingResults.Parse(await File.ReadAllTextAsync(ResultsPath));
    }

    /// <summary>
    /// Where the demo problem's results lie.
    /// </summary>
    private string ResultsPath => Path.Combine(_sandbox.Run.Results, $"{DemoRun.Slug}.json");

    /// <summary>
    /// Writes results over the collected ones, as an edit by hand does.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <returns>The write.</returns>
    private Task WriteResultsAsync(PreGradingResults results) =>
        // Over the demo problem's file
        RunFolder.WriteAsync(ResultsPath, results.ToJson());

    /// <summary>
    /// Checks every results file of the run.
    /// </summary>
    /// <returns>Every fault found.</returns>
    private async Task<IReadOnlyList<string>> CheckAsync() =>
        // The faults of all problems together
        [.. (await RunCheck.CheckAsync(_sandbox.Run, slugs: [], new FooRenderCheck()))
            .SelectMany(problem => problem.Faults)];

    /// <summary>
    /// A stand-in for the site's renderer, which can't draw a summary with the command <c>\foo</c> in it.
    /// </summary>
    private sealed class FooRenderCheck : IPreGradingRenderCheck
    {
        /// <inheritdoc/>
        public Task<IReadOnlyList<UnrenderedText>> FindUnrenderedAsync(
            PreGradingResults results, CancellationToken cancellationToken = default) =>
            // One per summary holding the command
            Task.FromResult<IReadOnlyList<UnrenderedText>>(
                [.. results.Proposals
                    .Where(proposal => proposal.Summary.Contains(@"\foo", StringComparison.Ordinal))
                    .Select(proposal => new UnrenderedText(proposal.EntryId, "summary", "Undefined command"))]);
    }
}
