using MathComps.Cli.Grading.Runs;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// A temporary place holding a run's folder, a checkout with the rules of marking, and what Claude Code would keep of
/// a workflow run.
/// </summary>
internal sealed class RunSandbox : IDisposable
{
    /// <summary>
    /// A run id shaped like the real ones.
    /// </summary>
    public const string RunId = "wf_00000000-000";

    /// <summary>
    /// When the run started, in milliseconds since the Unix epoch.
    /// </summary>
    private const long StartedAt = 1_798_400_000_000;

    /// <summary>
    /// How long the run took, in milliseconds.
    /// </summary>
    private const long Duration = 60_345;

    /// <summary>
    /// The temporary folder everything lives in.
    /// </summary>
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("pre-grading-tests");

    /// <summary>
    /// Starts a sandbox which holds only the rules of marking, in its checkout.
    /// </summary>
    public RunSandbox()
    {
        // The one file a run copies out of the checkout
        var rules = Directory.CreateDirectory(Path.Combine(RepositoryRoot, ".claude", "workflows", "pre-grade"));
        File.WriteAllText(Path.Combine(rules.FullName, "marking.md"), "# How to mark\n");
    }

    /// <summary>
    /// The run's folder.
    /// </summary>
    public RunFolder Run => new(Path.Combine(_root.FullName, "run"));

    /// <summary>
    /// The checkout holding the rules of marking.
    /// </summary>
    public string RepositoryRoot => Path.Combine(_root.FullName, "repository");

    /// <summary>
    /// Where Claude Code would keep every project's sessions.
    /// </summary>
    public string ProjectsFolder => Path.Combine(_root.FullName, "projects");

    /// <summary>
    /// The folder of the run's journal and transcripts.
    /// </summary>
    public string Transcripts =>
        // Under the session which started the run
        Path.Combine(ProjectsFolder, "-project", "session", "subagents", "workflows", RunId);

    /// <summary>
    /// Writes problem files as an export leaves them.
    /// </summary>
    /// <param name="problems">The problems.</param>
    /// <returns>The writes.</returns>
    public async Task ExportAsync(params ProblemSolutions[] problems)
    {
        // One file per problem
        foreach (var problem in problems)
            await RunFolder.WriteAsync(Path.Combine(Run.Problems, $"{problem.Problem}.json"), problem.ToJson());
    }

    /// <summary>
    /// Leaves behind what a finished workflow run does.
    /// </summary>
    /// <param name="summary">What the workflow's script returned.</param>
    /// <param name="answers">Every agent's answer by its label.</param>
    /// <returns>The writes.</returns>
    public async Task FinishAsync(object summary, IReadOnlyDictionary<string, object> answers)
    {
        // The run's record
        var record = new { status = "completed", result = summary, startTime = StartedAt, durationMs = Duration };

        // Filed where Claude Code keeps a session's workflows
        await RunFolder.WriteAsync(
            Path.Combine(ProjectsFolder, "-project", "session", "workflows", $"{RunId}.json"), record.ToScriptJson());

        // The launch, then an agent somebody stopped, which starts under no label and only fails
        List<string> journal =
        [
            new { type = "launched" }.ToScriptJson(),
            new { type = "started", agentId = "stopped" }.ToScriptJson(),
            new { type = "failed", agentId = "stopped" }.ToScriptJson(),
        ];

        // Every agent which answered
        foreach (var (index, (label, answer)) in answers.Index())
        {
            // A resumed run asked again under the same label, so the first answer is stale
            foreach (var (agent, given) in new[] { ($"early{index}", new { stale = true }), ($"late{index}", answer) })
            {
                // It starts under its label
                journal.Add(new { type = "started", agentId = agent, label }.ToScriptJson());

                // And answers under its id
                journal.Add(new { type = "result", agentId = agent, result = given }.ToScriptJson());
            }
        }

        // The journal, a line per event
        await RunFolder.WriteAsync(Path.Combine(Transcripts, "journal.jsonl"), string.Join('\n', journal) + "\n");
    }

    /// <summary>
    /// Exports the problems, leaves a finished run behind and collects it.
    /// </summary>
    /// <param name="summary">What the workflow returned.</param>
    /// <param name="answers">What its agents answered.</param>
    /// <param name="problems">The exported problems.</param>
    /// <returns>The write of the run's files.</returns>
    public async Task CollectAsync(
        object summary, IReadOnlyDictionary<string, object> answers, params ProblemSolutions[] problems)
    {
        // The exported problems
        await ExportAsync(problems);

        // The finished run
        await FinishAsync(summary, answers);

        // The copy of the scheme the agents were started with
        foreach (var problem in problems)
        {
            await RunFolder.WriteAsync(
                Path.Combine(Run.Reading, problem.Problem, "scheme-at-the-start.md"), $"{DemoRun.Started}\n");
        }

        // The run, collected
        await ResultsCollector.CollectAsync(Run, RunId, ProjectsFolder);
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // Everything under it
        _root.Delete(recursive: true);
}
