using MathComps.Cli.Grading.Runs;
using MathComps.Shared.Cli.Workflows;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// Tests reading what a run's agents did out of their transcripts: which models answered, and every call which did more
/// than read the run's files.
/// </summary>
public sealed class AuditTests : IDisposable
{
    /// <summary>
    /// The run's places on disk.
    /// </summary>
    private readonly RunSandbox _sandbox = new();

    /// <summary>
    /// Reading inside the run's pages and handing in an answer are all an agent may do, however the path there is
    /// spelled.
    /// </summary>
    /// <param name="tool">The tool the agent called.</param>
    /// <param name="path">The file it named, from the run's folder; null when it named none.</param>
    /// <param name="strays">How many calls should be named.</param>
    [Theory]
    [InlineData("Read", "reading/demo/problem.md", 0)]
    [InlineData("Read", "../link/reading/demo/problem.md", 0)]
    [InlineData("Read", "", 1)]
    [InlineData("StructuredOutput", null, 0)]
    [InlineData("Read", "reading/../problems/demo.json", 1)]
    [InlineData("Read", "reading-of-another-run/problem.md", 1)]
    [InlineData("Write", "reading/demo/problem.md", 1)]
    [InlineData("Bash", null, 1)]
    public async Task FindStrays_names_whatever_leaves_the_pages(string tool, string? path, int strays)
    {
        // A second way to the run's folder
        Directory.CreateDirectory(_sandbox.Run.Root);
        Directory.CreateSymbolicLink(Path.Combine(_sandbox.Run.Root, "..", "link"), _sandbox.Run.Root);

        // The call's input as a transcript writes it, an empty path left empty
        object input = path switch
        {
            null => new { },
            "" => new { file_path = path },
            _ => new { file_path = Path.Combine(_sandbox.Run.Root, path) },
        };

        // The transcript: what the agent was told, then its reply with the call
        string[] lines =
        [
            new { type = "user", message = new { content = "Mark the solution." } }.ToScriptJson(),
            new
            {
                type = "assistant",
                effort = "xhigh",
                message = new
                {
                    model = "claude-opus-5-6",
                    content = new object[]
                    {
                        new { type = "text", text = "Looking." },
                        new { type = "tool_use", name = tool, input },
                    },
                },
            }.ToScriptJson(),
        ];

        // The transcript on disk, under an agent's file name
        await RunFolder.WriteAsync(
            Path.Combine(_sandbox.Transcripts, "agent-one.jsonl"), string.Join('\n', lines) + "\n");

        // The run's record and journal, without which no run is found
        await _sandbox.FinishAsync(new { }, new Dictionary<string, object>());

        // The run as found on disk
        var run = await WorkflowRun.FindAsync(RunSandbox.RunId, _sandbox.ProjectsFolder);

        // The run's only agent
        var agent = Assert.Single(await run.ReadAgentsAsync());

        // The agent's model, and the calls it shouldn't have made
        Assert.Equal(["claude-opus-5-6 xhigh"], agent.Models);
        Assert.Equal(strays, agent.FindStrays(_sandbox.Run.Reading).Count);
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // The temporary places
        _sandbox.Dispose();
}
