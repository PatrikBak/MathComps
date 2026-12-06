using System.Collections.Immutable;
using MathComps.Domain.Contracts.Comments;
using MathComps.Domain.Contracts.Competitions;
using MathComps.Domain.Contracts.Selection;
using MathComps.Domain.Contracts.Users;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Comments;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Selection;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Selection;

/// <summary>
/// Covers <see cref="ProblemSelectionService"/> and <see cref="SelectionDiscussionService"/> over one seed: the field
/// mapping of the selection read, which proposals, boards and cycles it holds once groups open, which conversations
/// it lists, which discussions the discussions read holds, which of them a mark lands on and how far the seen read
/// finds each, and that each organization's selection holds its own alone and names the categories its reader leads.
/// </summary>
/// <remarks>
/// The seed is a pool of three proposals with a draft holding one. The October group has not opened and its
/// rounds are empty. The November group has not opened either, and has a board finalized into it. The September
/// group has opened, with a board finalized into it too, and its problem has a reviewer's conversation from before
/// the opening, another from after it, and a student's from after it. Each finalized board's problems sit in its
/// group's rounds. One problem sits in a December round no group runs any more, the way a corrected manifest leaves one. The
/// olympiad lists a category of its own and has a proposal of its own in the pool, under a number MathComps' pool
/// uses too, on a board of its own, with its commissioner's conversation about it. One comment stands in the
/// discussion of the first proposal, the first November problem, the September problem, the December problem, the
/// olympiad's proposal, and the first paper of every board.
/// </remarks>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class ProblemSelectionServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IProblemSelectionService>(fixture)
{
    /// <summary>
    /// The slug of the olympiad, the organization beside MathComps.
    /// </summary>
    private const string OlympiadSlug = "olympiad";

    /// <summary>
    /// A reviewer whose account is live.
    /// </summary>
    private readonly Guid _reviewerId = Guid.CreateVersion7();

    /// <summary>
    /// A reviewer whose account is deleted.
    /// </summary>
    private readonly Guid _goneReviewerId = Guid.CreateVersion7();

    /// <summary>
    /// A second reviewer, who posted in no discussion.
    /// </summary>
    private readonly Guid _secondReviewerId = Guid.CreateVersion7();

    /// <summary>
    /// A member of the olympiad's commission, on its list alone.
    /// </summary>
    private readonly Guid _commissionerId = Guid.CreateVersion7();

    /// <summary>
    /// A student, who talked to the examiner about the September problem once its group opened.
    /// </summary>
    private readonly Guid _studentId = Guid.CreateVersion7();

    /// <summary>
    /// The pool's proposals by their number. The first is filed, set aside, written in two languages, talked about
    /// and rated; the third is deleted.
    /// </summary>
    private readonly Dictionary<int, Guid> _pool = [];

    /// <summary>
    /// The November group's problems, round by round in the order the hosted levels run.
    /// </summary>
    private readonly List<Guid> _november = [];

    /// <summary>
    /// A problem of the opened September group, with a reviewer's conversations from before the opening and from
    /// after it, and a student's from after it.
    /// </summary>
    private Guid _openedId;

    /// <summary>
    /// The board finalized into the opened September group.
    /// </summary>
    private Guid _septemberBoardId;

    /// <summary>
    /// A problem of a December round no group runs any more, discussed.
    /// </summary>
    private Guid _releasedId;

    /// <summary>
    /// The October group, which the draft picks for and can still be finalized into.
    /// </summary>
    private Guid _octoberId;

    /// <summary>
    /// The draft, picking for the October group.
    /// </summary>
    private Guid _draftBoardId;

    /// <summary>
    /// The board finalized into the November group.
    /// </summary>
    private Guid _novemberBoardId;

    /// <summary>
    /// The first paper of the draft, discussed.
    /// </summary>
    private Guid _draftPaperId;

    /// <summary>
    /// The first paper of the board finalized into the November group, discussed.
    /// </summary>
    private Guid _novemberPaperId;

    /// <summary>
    /// The first paper of the board finalized into the opened September group, discussed.
    /// </summary>
    private Guid _septemberPaperId;

    /// <summary>
    /// The olympiad's proposal, discussed.
    /// </summary>
    private Guid _olympiadProposalId;

    /// <summary>
    /// The olympiad's board, holding its proposal.
    /// </summary>
    private Guid _olympiadBoardId;

    /// <summary>
    /// The first paper of the olympiad's board, discussed.
    /// </summary>
    private Guid _olympiadPaperId;

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services) =>
        // The services under test, with the rest of the selection.
        services.AddProblemSelectionServices();

    /// <summary>
    /// A proposal reads with its filing and with a text for every language it has a statement in: the solution
    /// where one is written and null where not, and the hints split into the ladder. The language it was first written
    /// in comes with them.
    /// </summary>
    [Fact]
    public Task A_proposal_reads_with_its_filing_and_its_texts() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The first proposal
        var proposal = selection.Proposals.Single(candidate => candidate.Id == _pool[1]);

        // Filed the way it was seeded
        Assert.Equal(
            (1, "Proposal 1", ProposalArea.Geometry, true, false),
            (proposal.Number, proposal.Title, proposal.Area, proposal.IsSetAside, proposal.IsUsed));

        // Its categories in the order they run, whatever order they were recommended in
        Assert.Equal(["elementary", "advanced"], proposal.RecommendedCategories);

        // A text in English and Slovak, the two it has statements in
        Assert.Equal([Language.SK, Language.EN], proposal.Texts.Keys.Order());

        // First written in English, the Slovak text a translation
        Assert.Equal(Language.EN, proposal.OriginalLanguage);

        // The English text
        var english = proposal.Texts[Language.EN];

        // The English statement, solution and two hints
        Assert.Equal(("Statement 1 in EN", "Solution 1 in EN"), (english.Statement, english.Solution));
        Assert.Equal(["Nudge", "Push"], english.Hints);

        // The Slovak text
        var slovak = proposal.Texts[Language.SK];

        // The Slovak statement, with no solution and no hints
        Assert.Equal("Statement 1 in SK", slovak.Statement);
        Assert.Null(slovak.Solution);
        Assert.Empty(slovak.Hints);
    });

    /// <summary>
    /// A proposal reads with the papers with no category it is recommended for, by the papers' ids.
    /// </summary>
    [Fact]
    public Task A_proposal_reads_with_the_papers_it_is_recommended_for() => RunTestAsync(async service =>
    {
        // A draft whose one paper has no category, the first proposal recommended for it
        var paperId = await QueryValueAsync(async context =>
        {
            // The draft's one paper
            var paper = SelectionSeed.NewBoardWithoutCategory(context, null, "Warm-up").Papers.Single();

            // The first proposal recommended for it
            context.ProposalPaperRecommendations.Add(
                new ProposalPaperRecommendation { ProposalId = _pool[1], PaperId = paper.Id });

            // Written
            await context.SaveChangesAsync();

            // The paper's id
            return paper.Id;
        });

        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The first proposal
        var proposal = selection.Proposals.Single(candidate => candidate.Id == _pool[1]);

        // Recommended for the paper
        Assert.Equal([paperId], proposal.RecommendedPapers);
    });

    /// <summary>
    /// A proposal reads with its grading note where its problem carries one, and with none where not. A note is
    /// written in one language, so a reviewer reading in another still gets it.
    /// </summary>
    [Fact]
    public Task A_proposal_reads_with_its_grading_note() => RunTestAsync(async service =>
    {
        // The selection, read in Slovak
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.SK);

        // The first proposal's note, which is written in English
        Assert.Equal(
            "GradingNote 1 in EN",
            selection.Proposals.Single(candidate => candidate.Id == _pool[1]).GradingNote);

        // No note on the second proposal, whose problem carries none
        Assert.Null(selection.Proposals.Single(candidate => candidate.Id == _pool[2]).GradingNote);
    });

    /// <summary>
    /// The selection reads MathComps' categories in the order they run, each with the hosted level it is, and every
    /// paper names the category it fills. Another organization's category stays out.
    /// </summary>
    [Fact]
    public Task The_categories_are_the_organizations_own_in_order() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // MathComps' three, easiest first
        Assert.Equal(
            [
                new SelectionCategoryDto("elementary", HostedCompetitionCategory.Elementary),
                new SelectionCategoryDto("intermediate", HostedCompetitionCategory.Intermediate),
                new SelectionCategoryDto("advanced", HostedCompetitionCategory.Advanced),
            ],
            selection.Categories);

        // The draft's papers, each naming its category
        Assert.Equal(
            ["elementary", "intermediate", "advanced"],
            selection.Boards.Single(board => board.Id == _draftBoardId).Papers.Select(paper => paper.Category));
    });

    /// <summary>
    /// The selection names the categories its reader leads, and none for a reader leading nothing there.
    /// </summary>
    [Fact]
    public Task The_read_names_the_readers_lead_categories() => RunTestAsync(async service =>
    {
        // MathComps' advanced category, the one the reviewer leads
        Assert.Equal(
            ["advanced"],
            (await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN)).LeadCategories);

        // None of the olympiad's for its commissioner, who leads nothing
        Assert.Empty(
            (await service.GetSelectionAsync(OlympiadSlug, _commissionerId, Language.EN)).LeadCategories);
    });

    /// <summary>
    /// A draft reads its slot rows laid out over its papers, each in its own position and an empty slot as null.
    /// An empty slot has no row, so a read that listed the rows as they come would slide the problem into the
    /// first slot.
    /// </summary>
    [Fact]
    public Task A_draft_reads_its_slots_in_place() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The draft
        var board = selection.Boards.Single(candidate => candidate.Id == _draftBoardId);

        // The draft's one problem, in the elementary paper's second slot
        Assert.Equal([null, _pool[2], null, null], board.Papers[0].Slots);

        // And its other papers empty
        Assert.All(board.Papers.Skip(1), paper => Assert.Equal([null, null, null, null], paper.Slots));
    });

    /// <summary>
    /// A finalized board whose group has not opened reads its slots off the group's rounds, in round order, and
    /// its problems count as used, as the opened September problem does: the December problem, outside the proposals
    /// in a round no group runs, has left the selection. A finalized board keeps no slot rows, so a read that took
    /// its slots from them would show it empty.
    /// </summary>
    [Fact]
    public Task A_finalized_board_reads_its_slots_off_its_rounds() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The November board
        var board = selection.Boards.Single(candidate => candidate.Id == _novemberBoardId);

        // The board's papers holding the rounds' problems
        Assert.Equal(
            _november.Select(problemId => (Guid?)problemId),
            board.Papers.SelectMany(paper => paper.Slots));

        // Read as finalized into a cycle still to open
        Assert.Equal(BoardStage.Finalized, board.Cycle?.Stage);

        // And its problems are in the selection, used beside the September one alone
        Assert.Equal(
            _november.Append(_openedId).Order(),
            selection.Proposals.Where(proposal => proposal.IsUsed).Select(proposal => proposal.Id).Order());
    });

    /// <summary>
    /// Once a group opens, the board finalized into it stays in the selection, read as opened, with its slots off the
    /// group's rounds, and its problems stay too. Of the conversations about them, the reviewer's stay, from before
    /// the opening and after it alike, and the student's from after it stays out.
    /// </summary>
    [Fact]
    public Task An_opened_board_stays_with_its_problems() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The September board
        var board = selection.Boards.Single(candidate => candidate.Id == _septemberBoardId);

        // Read as finalized into a cycle that has opened
        Assert.Equal(BoardStage.Opened, board.Cycle?.Stage);

        // Its papers holding the September problem
        Assert.Contains(_openedId, board.Papers.SelectMany(paper => paper.Slots));

        // The September problem still among the proposals
        Assert.Contains(selection.Proposals, proposal => proposal.Id == _openedId);

        // With the reviewer's conversations alone, the one from after the opening first
        Assert.Equal(
            [_reviewerId, _reviewerId],
            selection.Conversations
                .Where(conversation => conversation.ProposalId == _openedId)
                .Select(conversation => conversation.Author.Id));
    });

    /// <summary>
    /// A deleted proposal is gone from the read. A delete keeps the row under a stamp, so the read's own filter is
    /// all that keeps it out.
    /// </summary>
    [Fact]
    public Task A_deleted_proposal_is_gone_from_the_read() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // Without the third proposal
        Assert.DoesNotContain(selection.Proposals, proposal => proposal.Id == _pool[3]);
    });

    /// <summary>
    /// The discussions read holds what is said about the proposals in the selection, the problems the November and
    /// September boards took among them, and about the papers on its boards, the one finalized into the opened group
    /// included. What is said about the December problem, in a round no group runs, stays out, and so does what is
    /// said about the olympiad's proposal and paper. The second proposal, which nobody discusses, gets no entry.
    /// </summary>
    [Fact]
    public Task The_discussions_are_those_of_what_the_selection_holds() =>
        QueryAsync<ISelectionDiscussionService>(async (_, discussionService) =>
        {
            // The discussions, as the live reviewer reads them
            var discussions = await discussionService.GetDiscussionsAsync(
                Organization.MathCompsSlug, new CommentViewer(_reviewerId, IsAdmin: false));

            // The first proposal's, the November problem's and the September problem's discussions alone, each
            // holding its one comment
            Assert.Equivalent(
                new Dictionary<string, string>
                {
                    [_pool[1].ToString()] = $"On {_pool[1]}",
                    [_november[0].ToString()] = $"On {_november[0]}",
                    [_openedId.ToString()] = $"On {_openedId}",
                },
                discussions.Proposals.ToDictionary(thread => thread.Key, thread => Assert.Single(thread.Value).Content),
                strict: true);

            // The draft paper's, the November paper's and the September paper's discussions alone, each holding its
            // one comment
            Assert.Equivalent(
                new Dictionary<string, string>
                {
                    [_draftPaperId.ToString()] = $"On {_draftPaperId}",
                    [_novemberPaperId.ToString()] = $"On {_novemberPaperId}",
                    [_septemberPaperId.ToString()] = $"On {_septemberPaperId}",
                },
                discussions.Papers.ToDictionary(thread => thread.Key, thread => Assert.Single(thread.Value).Content),
                strict: true);
        });

    /// <summary>
    /// A mark lands on the discussions the selection holds, each at its own moment, one nobody has posted in included,
    /// and passes over the December problem and the olympiad's paper. Its answer names each discussion marked
    /// with that moment, and the read then finds the moment beside the seeded comments posted after it, a comment
    /// posted within the millisecond the moment names seen, and a discussion left unmarked carrying its comment alone.
    /// A later mark moves the moment on, a moment yet to come held to now, while a discussion it leaves out keeps the
    /// first.
    /// </summary>
    [Fact]
    public Task A_mark_lands_on_the_discussions_the_selection_holds() =>
        QueryAsync<ISelectionDiscussionService>(async (context, discussionService) =>
        {
            // The second reviewer, who posted in no discussion
            var secondReviewer = new CommentViewer(_secondReviewerId, IsAdmin: false);

            // MathComps' discussions, as the second reviewer reads them
            var discussions = await discussionService.GetDiscussionsAsync(Organization.MathCompsSlug, secondReviewer);

            // When each seeded comment was posted, as the database keeps it, by its discussion
            var postedAt = discussions.Proposals.Concat(discussions.Papers)
                .ToDictionary(thread => thread.Key, thread => Assert.Single(thread.Value).CreatedAt);

            // When the first proposal's comment was posted
            var firstPostedAt = postedAt[_pool[1].ToString()];

            // When the first proposal's comment was posted, to the millisecond, as a reader in the browser names it
            var firstSeenUpTo = firstPostedAt.AddTicks(-(firstPostedAt.Ticks % TimeSpan.TicksPerMillisecond));

            // The moment the mark is written, as precise as the database keeps it
            var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

            // An hour before the draft paper's comment was posted, so the comment stays new
            var paperSeenUpTo = postedAt[_draftPaperId.ToString()].AddHours(-1);

            // The second reviewer marks what they saw, each discussion up to its own moment, the December problem
            // and the olympiad's paper among them
            var marked = await discussionService.MarkDiscussionsSeenAsync(
                Organization.MathCompsSlug,
                secondReviewer,
                new Dictionary<Guid, DateTimeOffset>
                {
                    [_pool[1]] = firstSeenUpTo,
                    [_pool[2]] = now,
                    [_releasedId] = now,
                }.ToImmutableDictionary(),
                new Dictionary<Guid, DateTimeOffset>
                {
                    [_draftPaperId] = paperSeenUpTo,
                    [_olympiadPaperId] = now,
                }.ToImmutableDictionary());

            // The proposals in the selection marked, each at its own moment
            Assert.Equal(
                ImmutableDictionary.CreateRange(
                [
                    KeyValuePair.Create(_pool[1].ToString(), firstSeenUpTo),
                    KeyValuePair.Create(_pool[2].ToString(), now),
                ]),
                marked.Proposals);

            // The draft paper marked at its moment
            Assert.Equal(
                ImmutableDictionary.CreateRange([KeyValuePair.Create(_draftPaperId.ToString(), paperSeenUpTo)]),
                marked.Papers);

            // The December problem and the olympiad's paper, which MathComps' selection does not hold
            List<string> passedOver = [_releasedId.ToString(), _olympiadPaperId.ToString()];

            // No mark written on the December problem or the olympiad's paper
            Assert.False(await context.CommentSeenMarks.AnyAsync(mark => passedOver.Contains(mark.TargetId)));

            // How far the second reviewer has seen the discussions
            var seen = await discussionService.GetDiscussionsSeenAsync(Organization.MathCompsSlug, secondReviewer);

            // A function which tells whether the second reviewer saw a discussion or somebody else posted in it since
            static bool IsTouched(CommentThreadSeenDto discussion) =>
                discussion.SeenUpTo is not null || !discussion.NewPostedAt.IsEmpty;

            // Past the untouched ones, the marked proposals and the November and September problems nobody marked
            Assert.Equivalent(
                new Dictionary<string, CommentThreadSeenDto>
                {
                    [_pool[1].ToString()] = new(firstSeenUpTo, []),
                    [_pool[2].ToString()] = new(now, []),
                    [_november[0].ToString()] = new(null, [postedAt[_november[0].ToString()]]),
                    [_openedId.ToString()] = new(null, [postedAt[_openedId.ToString()]]),
                },
                seen.Proposals.Where(entry => IsTouched(entry.Value)).ToDictionary(),
                strict: true);

            // Past the untouched ones, the marked draft paper and the November and September papers nobody marked
            Assert.Equivalent(
                new Dictionary<string, CommentThreadSeenDto>
                {
                    [_draftPaperId.ToString()] = new(paperSeenUpTo, [postedAt[_draftPaperId.ToString()]]),
                    [_novemberPaperId.ToString()] = new(null, [postedAt[_novemberPaperId.ToString()]]),
                    [_septemberPaperId.ToString()] = new(null, [postedAt[_septemberPaperId.ToString()]]),
                },
                seen.Papers.Where(entry => IsTouched(entry.Value)).ToDictionary(),
                strict: true);

            // A later mark of the first proposal alone, claiming a moment a day ahead
            var later = await discussionService.MarkDiscussionsSeenAsync(
                Organization.MathCompsSlug,
                secondReviewer,
                ImmutableDictionary.CreateRange([KeyValuePair.Create(_pool[1], DateTimeOffset.UtcNow.AddDays(1))]),
                []);

            // The one discussion the later mark landed on, with its moment
            var (laterId, laterMoment) = Assert.Single(later.Proposals);

            // The first proposal, and no paper
            Assert.Equal(_pool[1].ToString(), laterId);
            Assert.Empty(later.Papers);

            // Held to now, since nothing posted tomorrow has been seen
            Assert.True(laterMoment <= DateTimeOffset.UtcNow);

            // How far the second reviewer has seen the discussions now
            var seenLater = await discussionService.GetDiscussionsSeenAsync(
                Organization.MathCompsSlug, secondReviewer);

            // The first proposal seen up to the later moment, the draft paper still up to the first
            Assert.Equal(laterMoment, seenLater.Proposals[_pool[1].ToString()].SeenUpTo);
            Assert.Equal(paperSeenUpTo, seenLater.Papers[_draftPaperId.ToString()].SeenUpTo);
        });

    /// <summary>
    /// A reviewer outside the organization, on another one's list, marks none of its discussions and reads how far
    /// they have seen none of them.
    /// </summary>
    [Fact]
    public Task A_reviewer_outside_the_organization_marks_and_reads_none_of_its_discussions() =>
        QueryAsync<ISelectionDiscussionService>(async (context, discussionService) =>
        {
            // The commissioner, on the olympiad's list alone
            var commissioner = new CommentViewer(_commissionerId, IsAdmin: false);

            // The commissioner marks MathComps' first proposal and its draft paper as seen up to now
            var marked = await discussionService.MarkDiscussionsSeenAsync(
                Organization.MathCompsSlug,
                commissioner,
                ImmutableDictionary.CreateRange([KeyValuePair.Create(_pool[1], DateTimeOffset.UtcNow)]),
                ImmutableDictionary.CreateRange([KeyValuePair.Create(_draftPaperId, DateTimeOffset.UtcNow)]));

            // None marked, and no mark written
            Assert.Empty(marked.Proposals);
            Assert.Empty(marked.Papers);
            Assert.False(await context.CommentSeenMarks.AnyAsync(mark => mark.UserId == _commissionerId));

            // How far the commissioner has seen MathComps' discussions
            var seen = await discussionService.GetDiscussionsSeenAsync(Organization.MathCompsSlug, commissioner);

            // None of them
            Assert.Empty(seen.Proposals);
            Assert.Empty(seen.Papers);
        });

    /// <summary>
    /// A draft reads the cycle it picks for, named in the language asked for, with when it opens, and reads as
    /// finalizable: the cycle still to open, its rounds empty, and the draft's papers pairing with them by level and
    /// size. What the slots hold doesn't count, so the draft's empty slots leave it finalizable.
    /// </summary>
    [Fact]
    public Task A_draft_reads_as_finalizable_into_its_cycle() => RunTestAsync(async service =>
    {
        // The selection, read in Slovak
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.SK);

        // The draft's cycle
        var cycle = selection.Boards.Single(board => board.Id == _draftBoardId).Cycle;

        // The draft finalizable into its cycle
        Assert.Equal(BoardStage.Finalizable, cycle?.Stage);

        // Opening when the October group does
        Assert.Equal(
            await QueryValueAsync(context => context.HostedGroups
                .Where(group => group.Id == _octoberId)
                .Select(group => group.OpensAt)
                .SingleAsync()),
            cycle?.OpensAt);

        // Named in Slovak
        await QueryAsync<IMetadataLocalizationService>((_, localization) =>
        {
            // The name the taxonomy gives its first round's node
            Assert.Equal(
                localization.GetNodeShortName(Language.SK, SelectionSeed.RoundPaths("october")[0]),
                cycle?.Name);

            // Nothing further to check
            return Task.CompletedTask;
        });
    });

    /// <summary>
    /// A draft can't be finalized into a group once one of the group's rounds holds a problem, since a board fills
    /// every round of a group at once.
    /// </summary>
    [Fact]
    public Task A_draft_whose_cycle_has_a_round_filled_is_unfinalizable() => RunTestAsync(async service =>
    {
        // One problem in one of October's rounds, the others still empty
        await QueryAsync(async context =>
        {
            // Any one of October's rounds
            var round = await context.Rounds.FirstAsync(candidate => candidate.HostedGroupId == _octoberId);

            // A problem in that round
            SelectionSeed.NewProposal(context, round, 300, 1);

            // Written
            await context.SaveChangesAsync();
        });

        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // So the draft can no longer be finalized into the October group
        Assert.Equal(
            BoardStage.Unfinalizable, selection.Boards.Single(board => board.Id == _draftBoardId).Cycle?.Stage);
    });

    /// <summary>
    /// A draft whose one paper has no category reads that paper with none, and as finalizable into a group whose one
    /// competition runs at no level, which is the round such a paper fills.
    /// </summary>
    [Fact]
    public Task A_paper_with_no_category_pairs_with_the_competition_with_no_level() => RunTestAsync(async service =>
    {
        // A school group still to open with its one competition at no level, and a board picking for it
        var boardId = await QueryValueAsync(async context =>
        {
            // The season October's rounds sit in
            var season = await context.Rounds
                .Where(round => round.HostedGroupId == _octoberId)
                .Select(round => round.Season)
                .FirstAsync();

            // The school group
            var school = SelectionSeed.NewGroup(
                context, season, "mc-school", DateTimeOffset.UtcNow.AddDays(20), ["mathcomps-special-school_a"]);

            // The board, its one paper of no category
            var board = SelectionSeed.NewBoardWithoutCategory(context, school, "School");

            // Written
            await context.SaveChangesAsync();

            // The board's id
            return board.Id;
        });

        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The school board as read
        var board = selection.Boards.Single(candidate => candidate.Id == boardId);

        // The school board's one paper, with no category
        Assert.Null(Assert.Single(board.Papers).Category);

        // And finalizable into the school group
        Assert.Equal(BoardStage.Finalizable, board.Cycle?.Stage);
    });

    /// <summary>
    /// Conversations read newest first, each with who held it, how many messages it holds and whether the problem
    /// still has the statement it was argued against, in any of its languages. The author carries their username and
    /// address, or neither once their account is deleted, and a deleted account's conversations stay in the
    /// selection.
    /// </summary>
    [Fact]
    public Task Conversations_read_with_their_authors_and_whether_their_statement_stands() =>
        RunTestAsync(async service =>
        {
            // The selection
            var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

            // The first proposal's conversations
            var conversations = selection.Conversations
                .Where(conversation => conversation.ProposalId == _pool[1])
                .ToList();

            // Newest first: the English statement and the Slovak one still stand, the older statement is gone, and
            // the deleted reviewer's conversation goes by nobody
            Assert.Equal(
                [
                    (new UserIdentityDto(_reviewerId, "Reviewer", "reviewer@example.com"), 2, false),
                    (new UserIdentityDto(_reviewerId, "Reviewer", "reviewer@example.com"), 1, false),
                    (new UserIdentityDto(_reviewerId, "Reviewer", "reviewer@example.com"), 1, true),
                    (new UserIdentityDto(_goneReviewerId, null, null), 1, false),
                ],
                conversations.Select(conversation => (
                    conversation.Author,
                    conversation.MessageCount,
                    conversation.HasOlderStatement)));
        });

    /// <summary>
    /// A proposal reads with every rating it was given, by the reviewers' names, each with who gave it, whether the
    /// reviewer reading gave it, and the scores as given, a score left out read as none. The difficulty on MathComps'
    /// one scale reads both on its own and among the rating's difficulties. A rater has no name once their account is
    /// deleted. A deleted account keeps its username, so a read ordering by it would still file the nameless rating
    /// under the name it no longer shows.
    /// </summary>
    [Fact]
    public Task Ratings_read_with_their_raters() => RunTestAsync(async service =>
    {
        // The selection, as the live reviewer reads it
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // The first proposal's ratings
        var ratings = selection.Proposals.Single(proposal => proposal.Id == _pool[1]).Ratings;

        // The reader's own, then the deleted reviewer's, which has no name to go by
        Assert.Equal(
            [
                (new UserIdentityDto(_reviewerId, "Reviewer", "reviewer@example.com"), true, 4.7m, 2),
                (new UserIdentityDto(_goneReviewerId, null, null), false, 5, null),
            ],
            ratings.Select(rating => (rating.Rater, rating.IsOwn, rating.Beauty, rating.Difficulty)));

        // The reader's difficulty among their rating's difficulties too
        Assert.Equal([new DifficultyScoreDto(null, 2)], ratings[0].Difficulties);

        // None in the deleted reviewer's
        Assert.Empty(ratings[1].Difficulties);
    });

    /// <summary>
    /// The selection reads as needing every language, since the migrations set MathComps' row that way: its problems
    /// go into the hosted rounds.
    /// </summary>
    [Fact]
    public Task MathComps_needs_every_language() => RunTestAsync(async service =>
    {
        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // Needing a text in every language
        Assert.True(selection.NeedsEveryLanguage);
    });

    /// <summary>
    /// The selection carries whatever its organization's row says, so an organization set to any one text reads as
    /// needing no more than one.
    /// </summary>
    [Fact]
    public Task The_organization_says_which_languages_it_needs() => RunTestAsync(async service =>
    {
        // MathComps set to any one text
        await QueryAsync(context => context.Organizations
            .Where(organization => organization.Slug == Organization.MathCompsSlug)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(organization => organization.NeedsEveryLanguage, false)));

        // The selection
        var selection = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // Needing no more than one text
        Assert.False(selection.NeedsEveryLanguage);
    });

    /// <summary>
    /// An organization's selection holds its own categories, proposals, boards, conversations and discussions alone,
    /// and says whether its own problems need every language: the olympiad's reads its one of each and needs any one
    /// language, and MathComps' reads none of the olympiad's. Only MathComps' boards pick for the hosted groups, so
    /// the olympiad's has no cycle to finalize into.
    /// </summary>
    [Fact]
    public Task An_organizations_selection_holds_its_own_alone() => RunTestAsync(async service =>
    {
        // The olympiad's selection, as the commissioner reads it
        var olympiad = await service.GetSelectionAsync(OlympiadSlug, _commissionerId, Language.EN);

        // Its one category, needing a text in any one language
        Assert.Equal(["C"], olympiad.Categories.Select(category => category.Name));
        Assert.False(olympiad.NeedsEveryLanguage);

        // Its one proposal, its one board and the commissioner's conversation about it
        Assert.Equal([_olympiadProposalId], olympiad.Proposals.Select(proposal => proposal.Id));
        Assert.Equal([_olympiadBoardId], olympiad.Boards.Select(board => board.Id));
        Assert.Equal([_olympiadProposalId], olympiad.Conversations.Select(conversation => conversation.ProposalId));

        // Its board picking for no cycle
        Assert.Null(olympiad.Boards.Single().Cycle);

        // MathComps' selection, as the live reviewer reads it
        var mathComps = await service.GetSelectionAsync(Organization.MathCompsSlug, _reviewerId, Language.EN);

        // None of the olympiad's in it
        Assert.DoesNotContain(mathComps.Proposals, proposal => proposal.Id == _olympiadProposalId);
        Assert.DoesNotContain(mathComps.Boards, board => board.Id == _olympiadBoardId);
        Assert.DoesNotContain(
            mathComps.Conversations, conversation => conversation.ProposalId == _olympiadProposalId);

        // The olympiad's discussions, as the commissioner reads them
        var discussions = await QueryValueAsync<ISelectionDiscussionService, SelectionDiscussionsDto>(
            (_, discussionService) => discussionService.GetDiscussionsAsync(
                OlympiadSlug, new CommentViewer(_commissionerId, IsAdmin: false)));

        // Its proposal's and its paper's alone
        Assert.Equal([_olympiadProposalId.ToString()], discussions.Proposals.Keys);
        Assert.Equal([_olympiadPaperId.ToString()], discussions.Papers.Keys);
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The reviewer whose account is live
        context.Users.Add(HostedSeed.NewUser(_reviewerId, "Reviewer"));

        // And the one whose account is deleted, the way deletion leaves it: the address cleared, the name kept
        var gone = HostedSeed.NewUser(_goneReviewerId, "Gone");
        gone.Email = null;
        gone.IsDeleted = true;
        context.Users.Add(gone);

        // The live reviewer on the MathComps organization's list
        SelectionSeed.NewMember(context, "reviewer@example.com", DateTimeOffset.UtcNow.AddDays(-30));

        // The reviewer made a lead of MathComps' advanced category
        SelectionSeed.NewLead(context, "reviewer@example.com", "advanced");

        // The second reviewer
        context.Users.Add(HostedSeed.NewUser(_secondReviewerId, "Second"));

        // The second reviewer on the MathComps organization's list too
        SelectionSeed.NewMember(context, "second@example.com", DateTimeOffset.UtcNow.AddDays(-30));

        // The season every round sits in
        var season = SelectionSeed.NewSeason(context);

        // The pool
        var pool = SelectionSeed.NewProposalsRound(context, season);

        // The first proposal, filed, set aside and written in two languages
        _pool[1] = SeedFiledProposal(context, pool);

        // The second, plain, which the draft holds
        _pool[2] = SelectionSeed.NewProposal(context, pool, 2, 2);

        // The third, deleted
        _pool[3] = SelectionSeed.NewProposal(context, pool, 3, 3);
        context.Proposals.Local.Single(proposal => proposal.ProblemId == _pool[3]).DeletedAt = DateTimeOffset.UtcNow;

        // The instant the groups and conversations are dated from
        var now = DateTimeOffset.UtcNow;

        // October, still to open, which the draft picks for
        var october = SelectionSeed.NewGroup(context, season, "october", now.AddDays(10));
        _octoberId = october.Id;

        // November, not yet open
        var november = SelectionSeed.NewGroup(context, season, "november", now.AddDays(40));

        // November's rounds full, four problems each
        foreach (var round in november.Rounds.ToList())
            foreach (var position in Enumerable.Range(1, 4))
                _november.Add(SelectionSeed.NewProposal(context, round, 100 + _november.Count, position));

        // A board finalized into November
        _novemberBoardId = SeedFinalizedBoard(context, november);

        // The November board's first paper
        _novemberPaperId = FirstPaperOf(context, _novemberBoardId);

        // September, already open
        var september = SelectionSeed.NewGroup(context, season, "september", now.AddDays(-1));

        // One problem in September's first round
        _openedId = SelectionSeed.NewProposal(context, september.Rounds.First(), 200, 1);

        // A board finalized into September
        _septemberBoardId = SeedFinalizedBoard(context, september);

        // The September board's first paper
        _septemberPaperId = FirstPaperOf(context, _septemberBoardId);

        // The reviewer's conversation about the September problem, from before its group opened
        SeedConversation(context, _openedId, _reviewerId, "Statement", now.AddDays(-2), "Turn");

        // The reviewer's second conversation about it, once its group opened
        SeedConversation(context, _openedId, _reviewerId, "Statement", now.AddHours(-1), "Turn");

        // The student
        context.Users.Add(HostedSeed.NewUser(_studentId, "Student"));

        // The student's conversation about the September problem, once its group opened
        SeedConversation(context, _openedId, _studentId, "Statement", now, "Turn");

        // A December round its group let go of
        var released = new Round
        {
            Id = Guid.CreateVersion7(),
            CompetitionId = CompetitionTreeSeed.Chain(context, SelectionSeed.RoundPaths("december")[0]).Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 12, 1),
            VisibleSince = now.AddDays(70),
        };
        context.Rounds.Add(released);

        // One problem in the December round
        _releasedId = SelectionSeed.NewProposal(context, released, 400, 1);

        // A draft picking for October, holding the second proposal in its second slot
        _draftBoardId = SelectionSeed.NewBoard(context, october, "Draft", null, _pool[2]).Id;

        // The draft's first paper
        _draftPaperId = FirstPaperOf(context, _draftBoardId);

        // The olympiad, listing a category of its own
        var olympiadId = SelectionSeed.NewOrganization(context, OlympiadSlug, "C");

        // The commissioner
        context.Users.Add(HostedSeed.NewUser(_commissionerId, "Commissioner"));

        // The commissioner on the olympiad's list
        SelectionSeed.NewMember(context, olympiadId, "commissioner@example.com", now.AddDays(-30));

        // The olympiad's proposal in the pool, under the number MathComps' first proposal holds
        _olympiadProposalId = SelectionSeed.NewProposal(context, olympiadId, pool, 1, 10);

        // The olympiad's board, holding its proposal in its first slot
        _olympiadBoardId = SelectionSeed.NewBoard(context, olympiadId, null, "Olympiad", _olympiadProposalId).Id;

        // The olympiad board's first paper
        _olympiadPaperId = FirstPaperOf(context, _olympiadBoardId);

        // The commissioner's conversation about the olympiad's proposal
        SeedConversation(context, _olympiadProposalId, _commissionerId, "Statement 1 in EN", now, "Ahoj");

        // A comment about the first proposal, a November problem, the September problem, the December one and the
        // olympiad's
        foreach (var proposalId in new[] { _pool[1], _november[0], _openedId, _releasedId, _olympiadProposalId })
            context.ProposalComments.Add(new ProposalComment
            {
                ProposalId = proposalId,
                CommentId = SeedComment(context, $"On {proposalId}"),
            });

        // A comment about the first paper of every board
        foreach (var paperId in new[] { _draftPaperId, _novemberPaperId, _septemberPaperId, _olympiadPaperId })
            context.SelectionPaperComments.Add(new SelectionPaperComment
            {
                PaperId = paperId,
                CommentId = SeedComment(context, $"On {paperId}"),
            });

        // The first proposal's oldest conversation, by the deleted reviewer
        SeedConversation(context, _pool[1], _goneReviewerId, "Statement 1 in EN", now.AddDays(-3), "Gone");

        // The first proposal's next conversation, about a statement since changed
        SeedConversation(context, _pool[1], _reviewerId, "Older statement", now.AddDays(-2), "Old");

        // The first proposal's conversation about its Slovak statement
        SeedConversation(context, _pool[1], _reviewerId, "Statement 1 in SK", now.AddDays(-1).AddHours(-1), "Hi");

        // The first proposal's newest conversation, about its English statement
        SeedConversation(context, _pool[1], _reviewerId, "Statement 1 in EN", now.AddDays(-1), "First", "Second");

        // MathComps' id, which its ratings carry
        var mathCompsId = SelectionSeed.MathCompsId(context);

        // The live reviewer's rating of the first proposal, the beauty on a tenth
        context.ProposalRatings.Add(new ProposalRating
        {
            ProposalId = _pool[1],
            UserId = _reviewerId,
            OrganizationId = mathCompsId,
            BeautyTop = 5,
            Beauty = 4.7m,
        });

        // And its difficulty, on MathComps' one scale
        context.ProposalRatingDifficulties.Add(new ProposalRatingDifficulty
        {
            ProposalId = _pool[1],
            UserId = _reviewerId,
            OrganizationId = mathCompsId,
            DifficultyTop = 5,
            Score = 2,
        });

        // And the deleted reviewer's, its beauty alone
        context.ProposalRatings.Add(new ProposalRating
        {
            ProposalId = _pool[1],
            UserId = _goneReviewerId,
            OrganizationId = mathCompsId,
            BeautyTop = 5,
            Beauty = 5,
        });

        // Written
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Tracks the first proposal: filed under geometry, recommended for two categories, set aside, with an English
    /// statement, solution, hints and grading note, and a Slovak statement alone.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="pool">The pool's round.</param>
    /// <returns>Its id.</returns>
    private static Guid SeedFiledProposal(MathCompsDbContext context, Round pool)
    {
        // The problem with an English statement and solution, filed in the pool
        var problemId = SelectionSeed.NewProposal(context, pool, 1, 1, Language.EN);

        // A Slovak statement with no solution beside it
        context.ProblemTexts.Add(SelectionSeed.NewText(problemId, DocumentType.Statement, Language.SK, 1));

        // An English ladder of two hints
        var hints = SelectionSeed.NewText(problemId, DocumentType.Hints, Language.EN, 1);
        hints.MarkdownText = HintsDocument.Join(["Nudge", "Push"]);
        context.ProblemTexts.Add(hints);

        // An English grading note
        context.ProblemTexts.Add(SelectionSeed.NewText(problemId, DocumentType.GradingNote, Language.EN, 1));

        // Its filing
        var proposal = context.Proposals.Local.Single(candidate => candidate.ProblemId == problemId);
        proposal.Area = ProposalArea.Geometry;
        proposal.IsSetAside = true;

        // Recommended for two categories, the harder one first
        SelectionSeed.Recommend(context, problemId, "advanced", "elementary");

        // The id
        return problemId;
    }

    /// <summary>
    /// Tracks a board finalized into a group: one paper per category of four slots, its slots the group's rounds.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="group">The group.</param>
    /// <returns>The board's id.</returns>
    private static Guid SeedFinalizedBoard(MathCompsDbContext context, HostedGroup group)
    {
        // A board picking for the group, with empty papers
        var board = SelectionSeed.NewBoard(context, group, group.Slug);

        // Finalized into it
        board.IsFinalized = true;

        // The id
        return board.Id;
    }

    /// <summary>
    /// The first paper of a board just tracked.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="boardId">The board.</param>
    /// <returns>The paper's id.</returns>
    private static Guid FirstPaperOf(MathCompsDbContext context, Guid boardId) =>
        // The board's paper in the first position
        context.SelectionPapers.Local.Single(paper => paper.BoardId == boardId && paper.Position == 0).Id;

    /// <summary>
    /// Tracks a comment by the live reviewer, linked to nothing yet.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="content"><inheritdoc cref="Comment.Content" path="/summary"/></param>
    /// <returns>The comment's id.</returns>
    private Guid SeedComment(MathCompsDbContext context, string content)
    {
        // The comment, at the top of its discussion
        var comment = new Comment { AuthorId = _reviewerId, Content = content, CreatedAt = DateTimeOffset.UtcNow };
        context.Comments.Add(comment);

        // The id
        return comment.Id;
    }

    /// <summary>
    /// Tracks a conversation about a problem with the turns given, in order.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="userId">Who held the conversation.</param>
    /// <param name="statement">The statement the conversation was argued on.</param>
    /// <param name="createdAt">When the conversation started.</param>
    /// <param name="turns">What was said, in order.</param>
    private static void SeedConversation(
        MathCompsDbContext context, Guid problemId, Guid userId, string statement, DateTimeOffset createdAt,
        params string[] turns)
    {
        // The session
        var sessionId = Guid.CreateVersion7();
        context.DefenseSessions.Add(new DefenseSession
        {
            Id = sessionId,
            UserId = userId,
            TargetKind = DefenseTargetKind.Problem,
            ProblemStatement = statement,
            ProblemReference = "Reference",
            ExaminerConfig = "{}",
            CreatedAt = createdAt,
        });

        // What it is about
        context.ProblemDefenses.Add(new ProblemDefense { DefenseSessionId = sessionId, ProblemId = problemId });

        // The session's turns
        foreach (var index in Enumerable.Range(0, turns.Length))
            context.DefenseTurns.Add(new DefenseTurn
            {
                SessionId = sessionId,
                Role = index % 2 == 0 ? TranscriptRole.Examiner : TranscriptRole.Candidate,
                Content = turns[index],
                Sequence = index,
                CreatedAt = createdAt.AddMinutes(index),
            });
    }
}
