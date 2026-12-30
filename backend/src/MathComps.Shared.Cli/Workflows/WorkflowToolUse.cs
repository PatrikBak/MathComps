using System.Text.Json;

namespace MathComps.Shared.Cli.Workflows;

/// <summary>
/// One call of a tool by an agent.
/// </summary>
/// <param name="Name">The tool's name.</param>
/// <param name="Input">What the tool was given.</param>
public sealed record WorkflowToolUse(string Name, JsonElement Input);
