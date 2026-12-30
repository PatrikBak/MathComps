using MathComps.Shared.Io;

namespace MathComps.Shared.Cli.Workflows;

/// <summary>
/// What one agent of a workflow run did, as its transcript tells it.
/// </summary>
/// <param name="Id">The agent's id, which names its transcript.</param>
/// <param name="Models">The models the agent answered with, with the effort where the transcript names one.</param>
/// <param name="ToolUses">The tools it called, in order.</param>
public sealed record WorkflowAgent(string Id, IReadOnlyList<string> Models, IReadOnlyList<WorkflowToolUse> ToolUses)
{
    /// <summary>
    /// Finds the calls which did anything but read inside a folder. Handing in the answer is none of them.
    /// </summary>
    /// <param name="folder">The folder the agent may read from.</param>
    /// <returns>The calls, in order.</returns>
    public IReadOnlyList<WorkflowToolUse> FindStrays(string folder)
    {
        // The tool an agent hands in its answer through, where the workflow asks for a shape
        const string answerTool = "StructuredOutput";

        // What a path inside the folder starts with
        var inside = FileUtilities.ResolveLinks(folder) + Path.DirectorySeparatorChar;

        // Every other call, and every read which leads out
        return
        [
            .. ToolUses.Where(use => use.Name != answerTool
                && !(use.Name == "Read"
                    && use.Input.TryGetProperty("file_path", out var path)
                    && path.GetString() is { Length: > 0 } target
                    && FileUtilities.ResolveLinks(target).StartsWith(inside, StringComparison.Ordinal))),
        ];
    }
}
