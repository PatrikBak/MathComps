using MathComps.Cli.Grading.Runs;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// Tests what the agents open: each text of the problem in one language, the hints on their own page, every
/// conversation under its numbers, the photographed pages, and no student's username.
/// </summary>
public sealed class ReadingFolderTests : IDisposable
{
    /// <summary>
    /// The run's places on disk.
    /// </summary>
    private readonly RunSandbox _sandbox = new();

    /// <summary>
    /// The folder the agents read the demo problem from.
    /// </summary>
    private string Home => Path.Combine(_sandbox.Run.Reading, DemoRun.Slug);

    /// <summary>
    /// The agents get the problem, the solutions and the scheme, no student's username and no hint on the problem's
    /// page.
    /// </summary>
    [Fact]
    public async Task WriteAsync_gives_the_agents_the_problem_and_no_name()
    {
        // Write what the agents read
        await ReadingFolder.WriteAsync(_sandbox.Run, [DemoRun.Problem], _sandbox.RepositoryRoot);

        // The problem's page
        var problem = await ReadAsync("problem.md");

        // English where there is some, the original otherwise
        Assert.Contains("Find the smallest $n$.", problem);
        Assert.Contains("Je to $5$.", problem);
        Assert.Contains("## Grading note\n\nA table needs no reason.", problem);

        // The hints are only on their own page
        Assert.DoesNotContain("Skúste", problem);
        Assert.Contains("Skúste", await ReadAsync("hints.md"));

        // Anna's solution page
        var solution = await ReadAsync("aaaaaaaa.md");

        // The messages keep their numbers and authors, the student's note is there
        Assert.Contains("### Message 2, Mathilda\n\nWhy?", solution);
        Assert.Contains("I had help from a friend.", solution);
        Assert.Contains("## Conversation 2", await ReadAsync("bbbbbbbb.md"));

        // What was already suggested for Boris
        Assert.Contains("Start with small numbers.", await ReadAsync("bbbbbbbb-ideas.md"));

        // The scheme under the name the input gives it
        Assert.Equal(
            $"{DemoRun.Started}\n", await ReadAsync($"{ReadingFolder.SchemeName(DemoRun.Started)}.md"));

        // Every page of the problem
        var pages = Directory.GetFiles(Home).Select(File.ReadAllText);

        // Anna is named on none of them
        Assert.DoesNotContain("anna", string.Concat(pages));

        // Everybody reads the same rules first
        Assert.Equal("# How to mark\n", await File.ReadAllTextAsync(Path.Combine(_sandbox.Run.Reading, "marking.md")));
    }

    /// <summary>
    /// A message's pages are copied beside the solution and named under its text, with what the examiner got of them. A
    /// page the export couldn't fetch is still said to have been sent.
    /// </summary>
    [Fact]
    public async Task WriteAsync_tells_of_every_page_the_text_leaves_out()
    {
        // Anna's first answer came with two photos, one of which the export couldn't fetch
        const string page = "page.jpg";
        var anna = DemoRun.Problem.Solutions[0];
        var message = anna.Conversations[0].Messages[1] with
        {
            PhotoTexts = ["Page one", ""],
            Photos = [page],
            Drawings = 2,
        };
        var conversation = anna.Conversations[0] with { Messages = [message] };
        var problem = DemoRun.Problem with { Solutions = [anna with { Conversations = [conversation] }] };

        // The page as the export left it
        await RunFolder.WriteAsync(Path.Combine(_sandbox.Run.Photos, page), "a photo");

        // Write what the agents read
        await ReadingFolder.WriteAsync(_sandbox.Run, [problem], _sandbox.RepositoryRoot);

        // Anna's solution page
        var solution = await ReadAsync("aaaaaaaa.md");

        // The page under a name which says where it belongs
        Assert.Equal("a photo", await ReadAsync("aaaaaaaa-1-1-1.jpg"));

        // What Anna's page says about the photos
        Assert.Contains("Pages photographed with this message: aaaaaaaa-1-1-1.jpg.", solution);
        Assert.Contains("drawings cut out of the pages: 2.", solution);
        Assert.Contains("couldn't be fetched: 1.", solution);
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // The temporary places
        _sandbox.Dispose();

    /// <summary>
    /// Reads one page about the demo problem.
    /// </summary>
    /// <param name="name">The file's name.</param>
    /// <returns>What it says.</returns>
    private Task<string> ReadAsync(string name) =>
        // Out of the problem's folder
        File.ReadAllTextAsync(Path.Combine(Home, name));
}
