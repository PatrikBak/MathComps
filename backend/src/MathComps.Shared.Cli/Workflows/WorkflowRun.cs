using System.Text.Json;
using System.Text.Json.Nodes;

namespace MathComps.Shared.Cli.Workflows;

/// <summary>
/// A finished run of a Claude Code workflow, as Claude Code keeps it on disk: the run's record, the journal with every
/// agent's answer, and a transcript per agent. Claude Code files them under the session that started the run.
/// </summary>
/// <param name="Result">What the workflow's script returned; null when the run ended without returning.</param>
/// <param name="Status">How the run ended.</param>
/// <param name="Error">What stopped the run; null when nothing did.</param>
/// <param name="FinishedAt">When the run ended.</param>
/// <param name="TranscriptFolder">The folder with the journal and the agents' transcripts.</param>
public sealed record WorkflowRun(
    JsonElement? Result, string Status, string? Error, DateTimeOffset FinishedAt, string TranscriptFolder)
{
    /// <summary>
    /// Where Claude Code keeps every project's sessions.
    /// </summary>
    public static string DefaultProjectsFolder =>
        // Under the user's own home
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");

    /// <summary>
    /// Finds a finished run among every project's sessions.
    /// </summary>
    /// <param name="runId">The run's id.</param>
    /// <param name="projectsFolder">The folder holding the projects.</param>
    /// <returns>The run.</returns>
    /// <exception cref="WorkflowRunNotFoundException">No run of the id has both a record and a journal.</exception>
    public static async Task<WorkflowRun> FindAsync(string runId, string projectsFolder)
    {
        // Every session of every project
        var sessions = Directory.Exists(projectsFolder)
            ? Directory.EnumerateDirectories(projectsFolder).SelectMany(Directory.EnumerateDirectories).ToList()
            : [];

        // The run's record, filed under one of them
        var record = sessions
            .Select(session => Path.Combine(session, "workflows", $"{runId}.json"))
            .FirstOrDefault(File.Exists);

        // The folder of its transcripts, filed the same way
        var transcripts = sessions
            .Select(session => Path.Combine(session, "subagents", "workflows", runId))
            .FirstOrDefault(folder => File.Exists(Path.Combine(folder, "journal.jsonl")));

        // A run missing either left nothing to read
        if (record is null || transcripts is null)
            throw new WorkflowRunNotFoundException(runId, projectsFolder);

        // The record as written
        var written = JsonNode.Parse(await File.ReadAllTextAsync(record))!.AsObject();

        // When the run ended, on this machine's clock
        var finishedAt = DateTimeOffset
            .FromUnixTimeMilliseconds(written["startTime"]!.GetValue<long>() + written["durationMs"]!.GetValue<long>())
            .ToLocalTime();

        // The record's part that matters, with where the rest is
        return new WorkflowRun(
            written["result"]?.Deserialize<JsonElement>(),
            written["status"]!.GetValue<string>(),
            written["error"]?.ToString(),
            finishedAt,
            transcripts);
    }

    /// <summary>
    /// Reads every agent's answer by the label the agent ran under. A resumed run can ask under a label again, and the
    /// later answer stands.
    /// </summary>
    /// <returns>Each answer by its label.</returns>
    public async Task<IReadOnlyDictionary<string, JsonElement>> ReadAnswersAsync()
    {
        // The label each agent started under
        var labels = new Dictionary<string, string>();

        // The answers so far
        var answers = new Dictionary<string, JsonElement>();

        // The run's journal
        await using var journal = File.OpenRead(Path.Combine(TranscriptFolder, "journal.jsonl"));

        // It has a line for every start and every end
        var lines = JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(journal, topLevelValues: true);
        await foreach (var line in lines)
        {
            // What the line is about
            var kind = line.GetProperty("type").GetString();

            // An agent starts under its label, or under none in a run somebody stopped
            if (kind == "started" && line.TryGetProperty("label", out var label))
                labels[line.GetProperty("agentId").GetString()!] = label.GetString()!;

            // It answers under its id
            else if (kind == "result"
                && line.TryGetProperty("result", out var answer)
                && answer.ValueKind != JsonValueKind.Null
                && labels.TryGetValue(line.GetProperty("agentId").GetString()!, out var asked))
                answers[asked] = answer;
        }

        // Every answer the run got
        return answers;
    }

    /// <summary>
    /// Reads what every agent of the run did.
    /// </summary>
    /// <returns>One per transcript, by the agent's id.</returns>
    public async Task<IReadOnlyList<WorkflowAgent>> ReadAgentsAsync()
    {
        // Each agent has a transcript of its own
        var transcripts = Directory.GetFiles(TranscriptFolder, "agent-*.jsonl").Order(StringComparer.Ordinal);

        // Read them one after another
        return await transcripts
            .ToAsyncEnumerable()
            .Select(async (string path, CancellationToken _) => await ReadAgentAsync(path))
            .ToListAsync();
    }

    /// <summary>
    /// Reads one agent's transcript.
    /// </summary>
    /// <param name="path">The transcript.</param>
    /// <returns>What the agent did.</returns>
    private static async Task<WorkflowAgent> ReadAgentAsync(string path)
    {
        // The transcript, a JSON value on every line
        await using var transcript = File.OpenRead(path);

        // The lines the agent wrote itself
        var replies = await JsonSerializer
            .DeserializeAsyncEnumerable<JsonElement>(transcript, topLevelValues: true)
            .Where(line => line.TryGetProperty("type", out var type) && type.GetString() == "assistant")
            .ToListAsync();

        // Every model it answered with, and at what effort
        var models = replies
            .Select(reply =>
            {
                // The effort stands beside the message, and not every model has one
                var effort = reply.TryGetProperty("effort", out var written) ? $" {written.GetString()}" : "";

                // The two together
                return $"{reply.GetProperty("message").GetProperty("model").GetString()}{effort}";
            })
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        // Every tool it called, out of the blocks of its replies
        var toolUses = replies
            .SelectMany(reply => reply.GetProperty("message").GetProperty("content").EnumerateArray())
            .Where(block => block.GetProperty("type").GetString() == "tool_use")
            .Select(block => new WorkflowToolUse(block.GetProperty("name").GetString()!, block.GetProperty("input")))
            .ToList();

        // The agent goes by its file's name
        return new WorkflowAgent(Path.GetFileNameWithoutExtension(path), models, toolUses);
    }
}
