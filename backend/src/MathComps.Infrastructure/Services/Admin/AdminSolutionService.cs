using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Organizations;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// Implements <see cref="IAdminSolutionService"/> over the database.
/// </summary>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="members"><inheritdoc cref="HostedGrading.FindGradedEntryAsync" path="/param[@name='members']"/></param>
public class AdminSolutionService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IOrganizationMemberService members) : IAdminSolutionService
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<ProblemStandings>> ReadStandingsAsync(
        string groupSlug, CancellationToken cancellationToken = default)
    {
        // This read's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The group's problems and sat entries.
        var group = await ReadGroupAsync(dbContext, groupSlug, cancellationToken);

        // The graded entries' counted conversations and grades, problem by problem.
        var gradings = await HostedGrading.ReadProblemGradingsAsync(
            dbContext, members, [.. group.Entries.Select(entry => entry.Spent)], cancellationToken);

        // The ids of the group's problems.
        var problemIds = group.Problems.Select(problem => problem.Id).ToList();

        // The solutions the AI has a proposal for, each by its problem and entry.
        var proposed = (await dbContext.GradeProposals
                .AsNoTracking()
                .Where(proposal => problemIds.Contains(proposal.PreGrading.ProblemId))
                .Select(proposal => new { proposal.PreGrading.ProblemId, proposal.EntryId })
                .ToListAsync(cancellationToken))
            .Select(proposal => (proposal.ProblemId, proposal.EntryId))
            .ToHashSet();

        // The instant each clock is read against.
        var now = DateTimeOffset.UtcNow;

        // Every problem with the entries of its round that hold a counted conversation about it.
        return
        [
            .. group.Problems.Select(problem => new ProblemStandings(
                problem.Slug,
                [
                    .. group.Entries
                        .Where(entry => entry.Spent.RoundId == problem.RoundId
                            && gradings.Of(entry.Spent.Id, problem.Id).Conversations > 0)
                        .Select(entry => new SolutionStanding(
                            entry.Spent.Id,
                            entry.Student,
                            StateOf(entry.Spent, gradings.Of(entry.Spent.Id, problem.Id).Grade, now),
                            proposed.Contains((problem.Id, entry.Spent.Id)))),
                ])),
        ];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ProblemSolutions>> ReadProblemsAsync(
        string groupSlug, CancellationToken cancellationToken = default)
    {
        // This read's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The group's problems and sat entries.
        var group = await ReadGroupAsync(dbContext, groupSlug, cancellationToken);

        // The instant each clock is read against.
        var now = DateTimeOffset.UtcNow;

        // The graded entries whose clock has stopped, each with the window its conversations count in.
        var graded = await HostedGrading.ReadGradedEntriesAsync(
            members,
            [.. group.Entries.Select(entry => entry.Spent).Where(entry => entry.HasEnded(now))],
            cancellationToken);

        // Their students.
        var userIds = graded.Select(entry => entry.UserId).Distinct().ToList();

        // The group's problems.
        var problemIds = group.Problems.Select(problem => problem.Id).ToList();

        // Every conversation those students held about those problems, in the order they are numbered, each with
        // its turns, their photos, the text read off those and how many drawings they hold.
        var conversations = await dbContext.DefenseSessions
            .AsNoTracking()
            .Where(session => userIds.Contains(session.UserId)
                && problemIds.Contains(session.ProblemTarget!.ProblemId))
            .InNumberOrder()
            .Select(session => new
            {
                session.UserId,
                session.ProblemTarget!.ProblemId,
                session.CreatedAt,
                Turns = session.Turns
                    .OrderBy(turn => turn.Sequence)
                    .Select(turn => new
                    {
                        turn.Id,
                        turn.Sequence,
                        turn.Role,
                        turn.Content,
                        turn.CreatedAt,
                        PhotoTexts = turn.Photos
                            .OrderBy(photo => photo.Position)
                            .Select(photo => photo.Text ?? string.Empty)
                            .ToList(),
                        PhotoIds = turn.Photos
                            .OrderBy(photo => photo.Position)
                            .Select(photo => photo.Id)
                            .ToList(),
                        Drawings = turn.Photos.Sum(photo => photo.Crops.Count),
                        turn.IsHintClick,
                    })
                    .ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        // Every text of those problems.
        var texts = await dbContext.ProblemTexts
            .AsNoTracking()
            .Where(text => problemIds.Contains(text.ProblemId))
            .OrderBy(text => text.DocumentType)
            .ThenBy(text => text.Language)
            .Select(text => new
            {
                text.ProblemId,
                Document = new ProblemDocument(
                    text.DocumentType, text.Language, text.IsOriginal, text.MarkdownText),
            })
            .ToListAsync(cancellationToken);

        // What those students said about their own solutions of those problems.
        var selfAssessments = await dbContext.ProblemSelfAssessments
            .AsNoTracking()
            .Where(assessment => userIds.Contains(assessment.UserId) && problemIds.Contains(assessment.ProblemId))
            .ToDictionaryAsync(
                assessment => (assessment.UserId, assessment.ProblemId),
                assessment => assessment.Comment,
                cancellationToken);

        // What the AI suggests for each solution now: of the runs that have a suggestion for it, the newest one's.
        var suggestions = (await dbContext.GradeProposals
                .AsNoTracking()
                .Where(proposal => problemIds.Contains(proposal.PreGrading.ProblemId))
                .Select(proposal => new
                {
                    proposal.PreGrading.ProblemId,
                    proposal.EntryId,
                    proposal.PreGrading.FinishedAt,
                    proposal.FeedbackIdeas,
                })
                .ToListAsync(cancellationToken))
            .GroupBy(proposal => (proposal.ProblemId, proposal.EntryId))
            .ToDictionary(
                runs => runs.Key,
                runs => new SolutionSuggestion(runs.MaxBy(proposal => proposal.FinishedAt)!.FeedbackIdeas));

        // Each student's conversations about each problem, still in order.
        var conversationsOf = conversations.ToLookup(conversation => (conversation.UserId, conversation.ProblemId));

        // Each problem's texts.
        var textsOf = texts.ToLookup(text => text.ProblemId, text => text.Document);

        // Each graded entry's window.
        var windows = graded.ToDictionary(entry => entry.Id, entry => entry.Window);

        // Every problem with its texts and the finished solutions of its round's entries.
        return
        [
            .. group.Problems.Select(problem => new ProblemSolutions(
                problem.Id,
                problem.Slug,
                [.. textsOf[problem.Id]],
                [
                    .. group.Entries
                        .Where(entry => entry.Spent.RoundId == problem.RoundId && windows.ContainsKey(entry.Spent.Id))
                        .Select(entry => new StudentSolution(
                            entry.Spent.Id,
                            entry.Student,
                            selfAssessments.GetValueOrDefault((entry.Spent.UserId, problem.Id)),
                            [
                                // Numbered before the ones that don't count are dropped, so each keeps its number
                                .. conversationsOf[(entry.Spent.UserId, problem.Id)]
                                    .Index()
                                    .Where(numbered => windows[entry.Spent.Id].Holds(numbered.Item.CreatedAt))
                                    .Select(numbered => new SolutionConversation(
                                        numbered.Index + 1,
                                        [
                                            // What was said while the entry counted
                                            .. numbered.Item.Turns
                                                .Where(turn => windows[entry.Spent.Id].Holds(turn.CreatedAt))
                                                .Select(turn => new SolutionMessage(
                                                    turn.Sequence,
                                                    turn.Id,
                                                    turn.Role,
                                                    turn.Content,
                                                    turn.PhotoTexts,
                                                    [.. turn.PhotoIds.Select(SolutionMessage.PageName)],
                                                    turn.Drawings,
                                                    turn.IsHintClick)),
                                        ])),
                            ],
                            Touched: false,
                            suggestions.GetValueOrDefault((problem.Id, entry.Spent.Id))))
                        // An entry that said nothing countable about the problem holds no solution of it
                        .Where(solution => solution.Conversations.Count > 0),
                ],
                Scheme: null)),
        ];
    }

    /// <summary>
    /// Reads a graded group's problems and the entries students sat in its rounds.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="groupSlug"><inheritdoc cref="HostedGroup.Slug" path="/summary"/></param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The problems in the group's order, and the sat entries by username.</returns>
    /// <exception cref="HostedGroupNotFoundException">No graded group goes by the slug.</exception>
    private static async Task<GroupToGrade> ReadGroupAsync(
        MathCompsDbContext dbContext, string groupSlug, CancellationToken cancellationToken)
    {
        // The group, if it is one that grades anybody, with the terms its entries run on.
        var group = await dbContext.HostedGroups
            .AsNoTracking()
            .Where(candidate => candidate.Slug == groupSlug && candidate.ClosesAt != null)
            .Select(candidate => new { candidate.Id, candidate.ClosesAt, candidate.ClockMinutes })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new HostedGroupNotFoundException();

        // Its problems, competition by competition.
        var problems = await dbContext.Problems
            .AsNoTracking()
            .Where(problem => problem.Round.HostedGroupId == group.Id)
            .OrderBy(problem => problem.Round.Competition.SortPath)
            .ThenBy(problem => problem.Number)
            .Select(problem => new GroupProblem(problem.Id, problem.Slug, problem.RoundId))
            .ToListAsync(cancellationToken);

        // Every entry the students sat in its rounds, by username, and by account among those with none.
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => entry.Round.HostedGroupId == group.Id && entry.StartedAt != null)
            .OrderBy(entry => entry.User.IsDeleted ? null : entry.User.Username)
            .ThenBy(entry => entry.UserId)
            .Select(entry => new
            {
                entry.Id,
                entry.UserId,
                entry.RoundId,
                entry.StartedAt,
                entry.FinishedAt,
                Student = entry.User.IsDeleted ? null : entry.User.Username,
            })
            .ToListAsync(cancellationToken);

        // The group as grading reads it.
        return new GroupToGrade(
            problems,
            [
                .. entries.Select(entry => new GroupEntry(
                    new HostedGrading.SpentEntry(
                        entry.Id,
                        entry.UserId,
                        entry.RoundId,
                        entry.StartedAt,
                        entry.FinishedAt,
                        group.ClosesAt,
                        group.ClockMinutes),
                    entry.Student)),
            ]);
    }

    /// <summary>
    /// Says how far one solution has got.
    /// </summary>
    /// <param name="entry">The entry the solution is graded under.</param>
    /// <param name="grade">Its grade, or null while nobody has given one.</param>
    /// <param name="now">The instant to read the entry's clock against.</param>
    /// <returns>The state.</returns>
    private static SolutionState StateOf(
        HostedGrading.SpentEntry entry, HostedGrading.GradeMark? grade, DateTimeOffset now)
    {
        // A running clock comes first, since what the student says can still change the grade
        if (!entry.HasEnded(now))
            return SolutionState.Running;

        // Past that, the grade says it
        return grade switch
        {
            { IsFinal: true } => SolutionState.Final,
            { Mark: not null } => SolutionState.Marked,
            _ => SolutionState.Finished,
        };
    }

    /// <summary>
    /// What a group holds that grading goes through.
    /// </summary>
    /// <param name="Problems">The group's problems in order.</param>
    /// <param name="Entries">The entries students sat in the group's rounds, by username.</param>
    private sealed record GroupToGrade(IReadOnlyList<GroupProblem> Problems, IReadOnlyList<GroupEntry> Entries);

    /// <summary>
    /// One problem of a group.
    /// </summary>
    /// <param name="Id"><inheritdoc cref="ProblemText.ProblemId" path="/summary"/></param>
    /// <param name="Slug"><inheritdoc cref="Problem.Slug" path="/summary"/></param>
    /// <param name="RoundId"><inheritdoc cref="Problem.RoundId" path="/summary"/></param>
    private sealed record GroupProblem(Guid Id, string Slug, Guid RoundId);

    /// <summary>
    /// One sat entry with the student who sat it.
    /// </summary>
    /// <param name="Spent">The entry.</param>
    /// <param name="Student"><inheritdoc cref="StudentSolution" path="/param[@name='Student']"/></param>
    private sealed record GroupEntry(HostedGrading.SpentEntry Spent, string? Student);
}
