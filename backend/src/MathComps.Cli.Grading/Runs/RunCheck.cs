using System.Text.Json;
using System.Text.RegularExpressions;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// Checks the results of a run offline: by the rules of the upload, against the exported problems, and by the
/// stricter rules of a run.
/// </summary>
public static class RunCheck
{
    /// <summary>
    /// Matches a message named by its number, such as <c>message 3</c> or <c>#3</c>.
    /// </summary>
    private static readonly Regex _messageNumber = new(
        @"(?<![\w&])#\d+|\b(?:message|msg|reply|replies)s?\.? (?:no\.? |number )?\d+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Finds everything wrong with the results of a run.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="slugs">The problems to check; empty for every results file.</param>
    /// <param name="renderCheck">The finder of the texts the site can't draw.</param>
    /// <returns>Each checked problem with its faults, none for a fine one.</returns>
    /// <exception cref="RunRefusedException">There are no results, or the exported problems can't be read.</exception>
    public static async Task<IReadOnlyList<CheckedProblem>> CheckAsync(
        RunFolder run, IReadOnlyList<string> slugs, IPreGradingRenderCheck renderCheck)
    {
        // Every problem with results
        IReadOnlyList<string> written = Directory.Exists(run.Results)
            ? [.. Directory.GetFiles(run.Results, "*.json").Order(StringComparer.Ordinal)
                .Select(path => Path.GetFileNameWithoutExtension(path))]
            : [];

        // The ones asked for, or all of them
        var named = slugs.Count > 0 ? slugs : written;

        // A check of nothing is no pass
        if (named.Count == 0)
            throw new NoResultsException(run.Results);

        // The exported problems of the round
        var round = await run.ReadProblemsAsync();

        // The code of every solution, since whoever writes a student's feedback reads their other solutions too
        var codes = round
            .SelectMany(problem => problem.Solutions)
            .Select(solution => SolutionCode.Of(solution.EntryId))
            .Distinct()
            .ToList();

        // One problem after another
        return await named
            .ToAsyncEnumerable()
            .Select(async (string slug, CancellationToken _) => new CheckedProblem(
                slug,
                await FindFaultsAsync(
                    run, slug, round.FirstOrDefault(problem => problem.Problem == slug), codes, renderCheck)))
            .ToListAsync();
    }

    /// <summary>
    /// Finds everything wrong with one problem's results.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="slug">The problem.</param>
    /// <param name="problem">The exported problem; null when there is none.</param>
    /// <param name="codes">The code of every solution of the round.</param>
    /// <param name="renderCheck">The finder of the texts the site can't draw.</param>
    /// <returns>Each fault as a line.</returns>
    private static async Task<IReadOnlyList<string>> FindFaultsAsync(
        RunFolder run,
        string slug,
        ProblemSolutions? problem,
        IReadOnlyList<string> codes,
        IPreGradingRenderCheck renderCheck)
    {
        // The files the check reads
        var path = Path.Combine(run.Results, $"{slug}.json");
        var reviewPath = Path.Combine(run.Review, $"{slug}.json");

        // Nothing to hold the results against
        if (problem is null)
            return [$"no solutions of it in {run.Problems}"];

        // No results to check
        if (!File.Exists(path))
            return [$"{path} is missing"];

        // Nothing says which solutions the run marked
        if (!File.Exists(reviewPath))
            return [$"{reviewPath} is missing, so nothing says which solutions the run marked"];

        // What the two files hold
        PreGradingResults results;
        ProblemReview review;

        try
        {
            // The results, read the way the upload reads them
            results = PreGradingResults.Parse(await File.ReadAllTextAsync(path));

            // What the run marked
            review = (await File.ReadAllTextAsync(reviewPath)).FromJson<ProblemReview>();
        }
        catch (JsonException exception)
        {
            // A file edited by hand may no longer read, and the message names the place in it
            return [exception.Message];
        }

        // The upload takes a file by its name
        if (results.Problem != slug)
            return [$"{path} holds the results of {results.Problem}"];

        // The texts the site can't draw
        var unrendered = await renderCheck.FindUnrenderedAsync(results);

        // Everything the upload would refuse, bar a trial's commit, which it is meant to refuse
        var refusals = PreGradingResultsCheck.FindRefusals(results, problem, unrendered)
            .Where(refusal => refusal is not CommitNotFullHash { GitCommit: RunCommit.Trial })
            .Select(refusal => refusal.Description);

        // A solution the run marked and the results lost
        var proposed = results.Proposals.Select(proposal => proposal.EntryId).ToHashSet();
        var lost = review.Solutions
            .Where(solution => !proposed.Contains(solution.EntryId))
            .Select(solution => $"{SolutionCode.Of(solution.EntryId)}: no proposal");

        // What a run's own rules find in each proposal
        var faults = results.Proposals.SelectMany(proposal => FaultsOf(proposal, codes)
            .Select(fault => $"{SolutionCode.Of(proposal.EntryId)}: {fault}"));

        // The scheme goes to the graders too
        return [.. refusals, .. lost, .. FaultsInText(results.Scheme, codes), .. faults];
    }

    /// <summary>
    /// Finds what is wrong with a proposal beyond what the upload refuses.
    /// </summary>
    /// <param name="proposal">The proposal.</param>
    /// <param name="codes">The code of every solution of the round.</param>
    /// <returns>Each fault as a phrase.</returns>
    private static IEnumerable<string> FaultsOf(GradeProposalResult proposal, IReadOnlyList<string> codes)
    {
        // What the proposal's points add up to
        var mark = proposal.TheirWork.Concat(proposal.Help).Sum(point => point.Points);

        // A grader has to see where the rest went
        if (mark < PreGradingResultsCheck.TopMark && proposal.Missing.Count == 0)
            yield return $"the mark is {mark}, and nothing is said to be missing";

        // Every text the agents wrote about the solution
        string?[] texts =
        [
            proposal.Summary,
            proposal.NeedsDecision,
            proposal.FeedbackIdeas,
            .. proposal.TheirWork.Select(point => point.Text),
            .. proposal.Help.Select(point => point.Text),
            .. proposal.Missing.Select(missing => missing.Text),
            .. proposal.Remarks.Select(remark => remark.Text),
        ];

        // What a person couldn't make sense of in each text
        foreach (var fault in texts.OfType<string>().SelectMany(text => FaultsInText(text, codes)))
            yield return fault;
    }

    /// <summary>
    /// Finds what a grader couldn't make sense of in one text: a message's number, or the code of a solution.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="codes">The code of every solution of the round.</param>
    /// <returns>Each fault as a phrase.</returns>
    private static IEnumerable<string> FaultsInText(string text, IReadOnlyList<string> codes)
    {
        // Nobody but the run knows these names
        foreach (var code in codes.Where(code => text.Contains(code, StringComparison.Ordinal)))
            yield return $"a text names the solution {code}: {text}";

        // The site counts messages its own way, so a number points at the wrong one
        if (_messageNumber.IsMatch(text))
            yield return $"a text names a message by number: {text}";
    }
}
