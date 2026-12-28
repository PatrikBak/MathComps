using System.ComponentModel;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Shared.Extensions;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Lists a group's solutions by problem, with how far each has got and whether it has a proposal. It prints no mark.
/// </summary>
/// <param name="solutions">The reader of the group's solutions.</param>
/// <param name="logger">The logger the list goes through.</param>
[Description("List a group's solutions by problem: how far each has got, and which have a proposal.")]
public class StatusCommand(IAdminSolutionService solutions, ILogger<StatusCommand> logger)
    : AsyncCommand<GroupSettings>
{
    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, GroupSettings settings)
    {
        // The read, which refuses a slug no graded group goes by.
        try
        {
            // Every problem with its solutions.
            foreach (var problem in await solutions.ReadStandingsAsync(settings.Group))
            {
                // How many of the problem's solutions stand in each state.
                var counts = Enum.GetValues<SolutionState>()
                    .Select(state =>
                        $"{problem.Solutions.Count(solution => solution.State == state)} {Word(state)}")
                    .ToJoinedString();

                // The problem's line.
                logger.LogInformation(
                    "{Problem}: {Counts}, {Proposed} with a proposal",
                    problem.Problem, counts, problem.Solutions.Count(solution => solution.HasProposal));

                // One line per solution under it.
                foreach (var solution in problem.Solutions)
                    logger.LogInformation(
                        "  {State} {EntryId} {Student}{Proposal}",
                        Word(solution.State), solution.EntryId, solution.Student ?? "(no username)",
                        solution.HasProposal ? ", has a proposal" : "");
            }

            // Listed.
            return 0;
        }
        // The slug is the caller's to fix.
        catch (HostedGroupNotFoundException exception)
        {
            // Say which slug found nothing.
            logger.LogError("{Refusal}: {Group}", exception.Message, settings.Group);

            // Nothing was listed.
            return 1;
        }
    }

    /// <summary>
    /// Writes a state as the list words it.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The state in lowercase.</returns>
    private static string Word(SolutionState state) =>
        // The member's own name, lowercased
        state.ToString().ToLowerInvariant();
}
