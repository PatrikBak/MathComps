using System.Text.Json.Nodes;
using MathComps.Shared.Extensions;
using MathComps.Shared.Serialization;

namespace MathComps.Shared.Cli.Workflows;

/// <summary>
/// Seals the input of a Claude Code workflow. The input reaches a workflow by being copied, so it carries a checksum
/// of itself, which the workflow's script makes again before it starts.
/// </summary>
public static class WorkflowSeal
{
    /// <summary>
    /// Writes an input as one line of JSON with its seal as the last property.
    /// </summary>
    /// <remarks>
    /// The seal is the CRC-32 of the input as <c>JSON.stringify</c> writes it. A script orders an object's digit-only
    /// keys first, so no object of the input may have a key made of digits alone. Its numbers are to be integers, since
    /// the two sides may write another kind differently.
    /// </remarks>
    /// <typeparam name="TInput">The input's type.</typeparam>
    /// <param name="input">The input.</param>
    /// <returns>The sealed JSON.</returns>
    public static string Seal<TInput>(TInput input)
    {
        // The input as the script will write it again
        var json = input.ToScriptJson();

        // The same input with the checksum beside it
        var sealedInput = JsonNode.Parse(json)!.AsObject();
        sealedInput["seal"] = json.ToCrc32Hex();

        // One line, ready to copy
        return sealedInput.ToScriptJson();
    }
}
