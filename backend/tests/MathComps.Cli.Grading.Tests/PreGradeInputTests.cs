using MathComps.Cli.Grading.Runs;
using MathComps.Shared.Cli.Workflows;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// Tests what a run is started with: which solutions it marks, whose whole rounds come along, and the seal the
/// workflow's script holds the input against.
/// </summary>
public class PreGradeInputTests
{
    /// <summary>
    /// A problem with something new is in the run with every solution and its state, and whoever has something to mark
    /// comes with all they wrote, on the problems left out too.
    /// </summary>
    [Fact]
    public void Of_marks_what_is_new_and_takes_each_students_whole_round()
    {
        // Anna's solution
        var anna = DemoRun.Problem.Solutions[0];

        // A problem left out of the run, with Anna under another entry and somebody who wrote on it alone
        var second = DemoRun.Problem with
        {
            Problem = "second",
            Solutions =
            [
                anna with { EntryId = Guid.Parse("01a30000-0000-7000-8000-0000eeeeeeee") },
                anna with { EntryId = Guid.Parse("01a30000-0000-7000-8000-0000dddddddd"), Student = "dana" },
            ],
        };

        // A grader has been at Anna's first one, which still has no suggestion, so it is new all the same
        var demo = DemoRun.Problem with
        {
            Solutions = [anna with { Touched = true }, .. DemoRun.Problem.Solutions.Skip(1)],
        };

        // A problem with nothing new on it
        var settled = DemoRun.Problem with { Problem = "settled", Solutions = [DemoRun.Problem.Solutions[2]] };

        // The run over the demo problem and the settled one
        var input = PreGradeInput.Of(
            "/run", RunCommit.Trial, round: [demo, second, settled], asked: [demo, settled]);

        // Only the problem with something new, each solution by where it stands
        var problem = Assert.Single(input.Problems);
        Assert.Equal(
            [("aaaaaaaa", SuggestionState.New), ("bbbbbbbb", SuggestionState.Open), ("cccccccc", SuggestionState.Kept)],
            problem.Solutions.Select(solution => (solution.Code, solution.State)));

        // The scheme under its copy's name
        Assert.Equal(ReadingFolder.SchemeName(DemoRun.Started), problem.Scheme);

        // Anna with both of hers and Boris with his, nobody else
        Assert.Equal(
            [
                [(DemoRun.Slug, "aaaaaaaa"), ("second", "eeeeeeee")],
                [(DemoRun.Slug, "bbbbbbbb")],
            ],
            input.Students.Select(student => student.Select(written => (written.Key, written.Value)).ToArray()));
    }

    /// <summary>
    /// The seal is the checksum the workflow's script makes of the input, a problem with no scheme included.
    /// </summary>
    [Fact]
    public void Seal_gives_the_checksum_the_workflow_script_makes()
    {
        // An input with every state, a problem with no scheme and letters past ASCII
        var input = new PreGradeInput(
            "/kolo/žiaci",
            "abc",
            [
                new PreGradeProblem(
                    "sum",
                    "scheme-1a2b3c4d",
                    [
                        new PreGradeSolution("ana", Length: 1000, SuggestionState.New),
                        new PreGradeSolution("ben", Length: 1000, SuggestionState.New),
                        new PreGradeSolution("cid", Length: 1000, SuggestionState.Open),
                        new PreGradeSolution("dan", Length: 1000, SuggestionState.Kept),
                    ]),
                new PreGradeProblem(
                    "product",
                    Scheme: null,
                    [
                        new PreGradeSolution("ana", Length: 1000, SuggestionState.New),
                        new PreGradeSolution("bob", Length: 1000, SuggestionState.New),
                    ]),
            ],
            [
                new Dictionary<string, string> { ["sum"] = "ana", ["product"] = "ana", ["other"] = "ana" },
                new Dictionary<string, string> { ["sum"] = "ben", ["product"] = "bob" },
                new Dictionary<string, string> { ["sum"] = "cid", ["other"] = "eva" },
            ]);

        // As the script writes it on one line, with the checksum it gets
        var expected = /*lang=json,strict*/ """
            {"folder":"/kolo/žiaci","gitCommit":"abc","problems":[
            {"slug":"sum","scheme":"scheme-1a2b3c4d","solutions":[
            {"code":"ana","length":1000,"state":"new"},{"code":"ben","length":1000,"state":"new"},
            {"code":"cid","length":1000,"state":"open"},{"code":"dan","length":1000,"state":"kept"}]},
            {"slug":"product","scheme":null,"solutions":[
            {"code":"ana","length":1000,"state":"new"},{"code":"bob","length":1000,"state":"new"}]}],
            "students":[{"sum":"ana","product":"ana","other":"ana"},{"sum":"ben","product":"bob"},
            {"sum":"cid","other":"eva"}],"seal":"9d9df9af"}
            """.ReplaceLineEndings("");

        // Byte for byte
        Assert.Equal(expected, WorkflowSeal.Seal(input));
    }

    /// <summary>
    /// A character past the basic plane, which the serializer escapes and a script doesn't, gets the script's checksum.
    /// </summary>
    [Fact]
    public void Seal_takes_an_emoji_as_the_workflow_script_does()
    {
        // A folder with an emoji in its name, and nothing else to run
        var input = new PreGradeInput("/kolo/žiaci 😇", "abc", Problems: [], Students: []);

        // Sealed for the script
        var sealedInput = WorkflowSeal.Seal(input);

        // The emoji written as it is, with the script's checksum
        Assert.Equal(
            /*lang=json,strict*/ """
            {"folder":"/kolo/žiaci 😇","gitCommit":"abc","problems":[],"students":[],"seal":"c4037ea7"}
            """,
            sealedInput);
    }
}
