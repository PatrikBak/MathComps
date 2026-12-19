using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Defense;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Defense;

/// <summary>
/// Covers <see cref="DefenseTargetGuard"/>: the arms deciding whether a problem may be argued at all, the entry
/// lookup deciding whether this student may argue an embargoed one, and the read saying whether they are competing
/// on it. The rule that lookup feeds is pure and pinned in <see cref="Competitions.HostedEntryRulesEntitlementTests"/>;
/// what is covered here is the queries, which the guard writes itself.
/// </summary>
/// <remarks>
/// The guard takes a problem from the caller and never re-checks which round or student its entry lookup
/// matched, so a row satisfying it for the wrong round or the wrong student opens an embargoed problem with
/// nothing downstream to stop it, which is why the scoping cases below are the ones that matter most. The same
/// mismatch in the competing read would spare the wrong student the daily spend ceiling.
/// </remarks>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class DefenseTargetGuardPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IDefenseTargetGuard>(fixture)
{
    /// <summary>
    /// The student holding no entry, whose account carries no address.
    /// </summary>
    private readonly Guid _studentId = Guid.CreateVersion7();

    /// <summary>
    /// A student who prepares competitions, whose address is on the MathComps organization's list capitalized
    /// differently from how the account carries it.
    /// </summary>
    private readonly Guid _preparerId = Guid.CreateVersion7();

    /// <summary>
    /// A problem of the ordinary archive, sitting in a round no hosted group runs, with no hints.
    /// </summary>
    private readonly Guid _archiveProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem of the same archive round with hints and a solution.
    /// </summary>
    private readonly Guid _hintedArchiveProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem of the same archive round with hints but no solution.
    /// </summary>
    private readonly Guid _hintedUnsolvedArchiveProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem with hints and a solution in an archive round still under embargo, which no hosted group runs.
    /// </summary>
    private readonly Guid _hintedEmbargoedArchiveProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem of a hosted round still under embargo, which nobody has spent an entry into.
    /// </summary>
    private readonly Guid _embargoedProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem parked among the proposals and filed by a live proposal, sitting in a round no hosted group runs
    /// and whose embargo has not lifted.
    /// </summary>
    private readonly Guid _proposedProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem parked among the proposals whose proposal has been deleted.
    /// </summary>
    private readonly Guid _deletedProposalProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem parked among the proposals that no proposal files.
    /// </summary>
    private readonly Guid _unfiledProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem parked among the proposals and filed by a live proposal of the olympiad's pool.
    /// </summary>
    private readonly Guid _olympiadProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A member of the olympiad's commission, on its list alone.
    /// </summary>
    private readonly Guid _commissionerId = Guid.CreateVersion7();

    /// <summary>
    /// A problem of a second hosted round, embargoed until the same instant, which the student does hold an
    /// entry into. What the scoping cases vary against the embargoed problem.
    /// </summary>
    private readonly Guid _enteredProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A student holding an entry into the second round and none into the first.
    /// </summary>
    private readonly Guid _neighbourId = Guid.CreateVersion7();

    /// <summary>
    /// A student who gave their entry into the second round up for the problems rather than sitting it.
    /// </summary>
    private readonly Guid _forfeiterId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // What the guard asks about the student asking.
        services.AddOrganizationMembers();

        // The guard under test.
        services.AddScoped<IDefenseTargetGuard, DefenseTargetGuard>();
    }

    /// <summary>
    /// An archive problem with no hints cannot be argued, however public it is. That is a policy rather than a fact
    /// about the shape — the conversation would work — so nothing but this check enforces it, and it has to fire
    /// ahead of the embargo rule, which an archive round with no instant on it would pass straight through.
    /// </summary>
    [Fact]
    public Task An_archive_problem_without_hints_cannot_be_argued() => RunTestAsync(async guard =>
        // A real problem, in a real round, that no hosted group runs and nobody wrote hints for
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_archiveProblemId))));

    /// <summary>
    /// An archive problem with hints and a solution is open to a student holding no entry and on no list, so a guard
    /// refusing every archive problem fails here.
    /// </summary>
    [Fact]
    public Task An_archive_problem_with_hints_can_be_argued_by_anybody() => RunTestAsync(async guard =>
        // Cleared, with nothing spent and on no list
        await guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_hintedArchiveProblemId)));

    /// <summary>
    /// Hints open no problem the examiner has nothing to reason from, so one with no solution stays shut.
    /// </summary>
    [Fact]
    public Task An_archive_problem_with_hints_but_no_solution_cannot_be_argued() => RunTestAsync(async guard =>
        // Hints written, the solution not yet
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_hintedUnsolvedArchiveProblemId))));

    /// <summary>
    /// Hints open only a problem the archive serves, so one whose round is still under embargo stays shut. No group
    /// runs that round and nobody can enter it, so a guard reading the hints alone would clear it.
    /// </summary>
    [Fact]
    public Task An_archive_problem_with_hints_under_embargo_cannot_be_argued() => RunTestAsync(async guard =>
        // Hints written, the round not open yet
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_hintedEmbargoedArchiveProblemId))));

    /// <summary>
    /// A problem id naming nothing answers the same way a real but unhostable one does, rather than falling
    /// through the lookup into a null of its own.
    /// </summary>
    [Fact]
    public Task A_problem_id_that_names_nothing_cannot_be_argued() => RunTestAsync(async guard =>
        // An id the archive has never held
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(Guid.CreateVersion7()))));

    /// <summary>
    /// A parked problem is the reviewers' alone, so a student off the MathComps organization's list is told it is
    /// not there, the answer an archive problem gets, rather than the embargo refusal a hosted problem gets.
    /// </summary>
    [Fact]
    public Task A_problem_among_the_proposals_is_not_there_for_a_student_off_the_list() => RunTestAsync(
        async guard =>
            // Signed in, on no list
            await Assert.ThrowsAsync<HostedProblemNotFoundException>(
                () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_proposedProblemId))));

    /// <summary>
    /// A preparer argues a parked problem a live proposal files. Every refusal of a proposal varies one thing from
    /// this case, so a guard turning the reviewers away too fails here.
    /// </summary>
    [Fact]
    public Task A_problem_among_the_proposals_can_be_argued_by_a_preparer() => RunTestAsync(async guard =>
        // Cleared, on a round nobody has entered or could
        await guard.EnsureCanDefendAsync(_preparerId, new ProblemTarget(_proposedProblemId)));

    /// <summary>
    /// A deleted proposal is gone from the selection, so even a preparer is told its problem is not there. The
    /// problem still sits in the proposals round, so a guard reading only where a problem sits would clear it as
    /// it clears the preparer case above.
    /// </summary>
    [Fact]
    public Task A_problem_whose_proposal_was_deleted_cannot_be_argued_by_a_preparer() => RunTestAsync(
        async guard =>
            // Preparing the competitions, on a problem the pool dropped
            await Assert.ThrowsAsync<HostedProblemNotFoundException>(
                () => guard.EnsureCanDefendAsync(_preparerId, new ProblemTarget(_deletedProposalProblemId))));

    /// <summary>
    /// A problem parked in the proposals round with no proposal filing it was never taken into the pool, so a
    /// preparer is told it is not there either.
    /// </summary>
    [Fact]
    public Task A_problem_no_proposal_files_cannot_be_argued_by_a_preparer() => RunTestAsync(async guard =>
        // Preparing the competitions, on a problem nobody proposed
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_preparerId, new ProblemTarget(_unfiledProblemId))));

    /// <summary>
    /// A proposal is argued by the members of the organization whose pool it is in alone: the commissioner argues
    /// the olympiad's, and a preparer, on MathComps' list, is told it is not there, as the commissioner is of
    /// MathComps' own.
    /// </summary>
    [Fact]
    public Task A_proposal_is_argued_by_its_organizations_members_alone() => RunTestAsync(async guard =>
    {
        // The commissioner cleared on the olympiad's proposal
        await guard.EnsureCanDefendAsync(_commissionerId, new ProblemTarget(_olympiadProblemId));

        // The preparer refused it, like a problem that is not there
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_preparerId, new ProblemTarget(_olympiadProblemId)));

        // And the commissioner refused MathComps' proposal the same way
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_commissionerId, new ProblemTarget(_proposedProblemId)));
    });

    /// <summary>
    /// An embargoed hosted problem cannot be argued by a student holding no entry into its round, which is the
    /// embargo rule reached through this guard.
    /// </summary>
    [Fact]
    public Task An_embargoed_hosted_problem_cannot_be_argued_without_an_entry() => RunTestAsync(
        async guard =>
            // Nothing spent on the round it sits in
            await Assert.ThrowsAsync<HostedEntryRequiredException>(
                () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_embargoedProblemId))));

    /// <summary>
    /// An entry buys the round it was taken into and not the one beside it. Both are embargoed until the same
    /// instant, so a guard matching an entry without checking which round it names would open an embargoed
    /// problem to anybody holding an entry anywhere.
    /// </summary>
    [Fact]
    public Task An_entry_into_one_round_does_not_open_a_problem_of_another() => RunTestAsync(
        async guard =>
            // An entry, just not into the round this problem sits in
            await Assert.ThrowsAsync<HostedEntryRequiredException>(
                () => guard.EnsureCanDefendAsync(_neighbourId, new ProblemTarget(_embargoedProblemId))));

    /// <summary>
    /// An entry belongs to the student who spent it. A guard asking only whether the round had been entered at
    /// all would open it to everybody once the first student walked in.
    /// </summary>
    [Fact]
    public Task Another_students_entry_does_not_open_the_problem() => RunTestAsync(async guard =>
        // The neighbour's entry is into exactly the round this problem sits in, and is not this student's
        await Assert.ThrowsAsync<HostedEntryRequiredException>(
            () => guard.EnsureCanDefendAsync(_studentId, new ProblemTarget(_enteredProblemId))));

    /// <summary>
    /// The student's own entry into the round a problem sits in opens it. The case the two above are varied from, so
    /// a guard that refused everybody would not pass them.
    /// </summary>
    [Fact]
    public Task The_students_own_entry_opens_the_problem() => RunTestAsync(async guard =>
        // Cleared on the round they entered
        await guard.EnsureCanDefendAsync(_neighbourId, new ProblemTarget(_enteredProblemId)));

    /// <summary>
    /// An entry given up for the problems opens them to the examiner too. Giving it up is how a student reads
    /// an embargoed set without competing for it, so a lookup narrowed to a clock that ran would shut the
    /// conversation on exactly the problems the entry was spent to reach.
    /// </summary>
    [Fact]
    public Task An_entry_given_up_opens_the_problem_too() => RunTestAsync(async guard =>
        // Cleared on the round they forfeited into
        await guard.EnsureCanDefendAsync(_forfeiterId, new ProblemTarget(_enteredProblemId)));

    /// <summary>
    /// A student who prepares competitions argues an embargoed problem holding no entry, preparing them being what
    /// opens a competition before its embargo lifts. The refusal of another organization's member is varied from it.
    /// </summary>
    [Fact]
    public Task A_preparer_argues_an_embargoed_problem_holding_no_entry() => RunTestAsync(async guard =>
        // Cleared on a round nobody has entered
        await guard.EnsureCanDefendAsync(_preparerId, new ProblemTarget(_embargoedProblemId)));

    /// <summary>
    /// A student is competing on a problem while their own clock in its round runs. The case every competing check
    /// below varies one thing from, so a read that said no to everybody would not pass them.
    /// </summary>
    [Fact]
    public Task A_student_whose_clock_runs_is_competing() => RunTestAsync(async guard =>
        // Competing, on the three-hour clock the neighbour started in the round as the seed ran
        Assert.True(await guard.IsCompetingAsync(_neighbourId, new ProblemTarget(_enteredProblemId))));

    /// <summary>
    /// Once the student's clock has run out they are no longer competing, though the entry still opens the problem.
    /// A read asking only whether the entry exists would spare a past competition's problems the ceiling forever.
    /// </summary>
    [Fact]
    public Task A_student_whose_clock_ran_out_is_not_competing() => RunTestAsync(async guard =>
    {
        // The neighbour's three-hour clock started four hours ago, so it ran out an hour ago
        await QueryAsync(async context =>
        {
            // The neighbour's entry
            var entry = await context.HostedEntries.SingleAsync(candidate => candidate.UserId == _neighbourId);

            // Its clock started then
            entry.StartedAt = DateTimeOffset.UtcNow.AddHours(-4);

            // Commit the start
            await context.SaveChangesAsync();
        });

        // No longer competing
        Assert.False(await guard.IsCompetingAsync(_neighbourId, new ProblemTarget(_enteredProblemId)));
    });

    /// <summary>
    /// An entry given up for the problems ran no clock, so the student is not competing on them.
    /// </summary>
    [Fact]
    public Task A_student_who_gave_their_entry_up_is_not_competing() => RunTestAsync(async guard =>
        // Not competing, though the forfeiter's entry is into the very round the neighbour competes in
        Assert.False(await guard.IsCompetingAsync(_forfeiterId, new ProblemTarget(_enteredProblemId))));

    /// <summary>
    /// A clock counts for the student who started it, and in the round it started in. A read matching any student's
    /// entry, or an entry into any round, would spare whoever asks next.
    /// </summary>
    [Fact]
    public Task Only_the_students_own_clock_in_the_round_makes_them_competing() => RunTestAsync(async guard =>
    {
        // Another student is not competing on the round the neighbour's clock runs in
        Assert.False(await guard.IsCompetingAsync(_studentId, new ProblemTarget(_enteredProblemId)));

        // Nor is the neighbour on the other round of the same group
        Assert.False(await guard.IsCompetingAsync(_neighbourId, new ProblemTarget(_embargoedProblemId)));
    });

    /// <summary>
    /// A problem no group hosts is nothing anybody competes on, so a preparer arguing a proposal is held to the
    /// ceiling like anybody practising.
    /// </summary>
    [Fact]
    public Task Nobody_competes_on_a_problem_no_group_hosts() => RunTestAsync(async guard =>
        // The preparer is not competing on a problem parked among the proposals
        Assert.False(await guard.IsCompetingAsync(_preparerId, new ProblemTarget(_proposedProblemId))));

    /// <summary>
    /// Only MathComps' members prepare the competitions, so a member of another organization holding no entry is held
    /// to the embargo like any student. A guard asking about any list, or about the list of the organization whose pool
    /// a problem came from, would open the competitions to every organization's members.
    /// </summary>
    [Fact]
    public Task A_member_of_another_organization_does_not_prepare_the_competitions() => RunTestAsync(
        async guard =>
            // The commissioner, on the olympiad's list alone, on a round nobody has entered
            await Assert.ThrowsAsync<HostedEntryRequiredException>(
                () => guard.EnsureCanDefendAsync(_commissionerId, new ProblemTarget(_embargoedProblemId))));

    /// <summary>
    /// Preparing competitions does not make an archive problem without hints arguable. Whether the site hosts a
    /// problem at all is settled before any question of timing, so a waiver that reached it would open every problem
    /// on the site.
    /// </summary>
    [Fact]
    public Task A_preparer_still_cannot_argue_an_archive_problem_without_hints() => RunTestAsync(async guard =>
        // A student who prepares competitions, on a problem that was never one of the site's own
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => guard.EnsureCanDefendAsync(_preparerId, new ProblemTarget(_archiveProblemId))));

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The students the checks are made as.
        context.Users.AddRange(
            new User { Id = _studentId, ExternalId = "ext-student", Username = "Student" },
            new User
            {
                Id = _preparerId,
                ExternalId = "ext-preparer",
                Username = "Preparer",
                Email = "Preparer@example.com",
            },
            new User { Id = _neighbourId, ExternalId = "ext-neighbour", Username = "Neighbour" },
            new User { Id = _forfeiterId, ExternalId = "ext-forfeiter", Username = "Forfeiter" },
            new User
            {
                Id = _commissionerId,
                ExternalId = "ext-commissioner",
                Username = "Commissioner",
                Email = "commissioner@example.com",
            });

        // The preparer's address on the MathComps organization's list, lowercased as the list keeps it, which lets
        // them past a competition's gates and into the proposals.
        SelectionSeed.NewMember(context, "preparer@example.com", DateTimeOffset.UtcNow);

        // The season the round below sits in.
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The roots the rounds' nodes hang off: the archive's, and the site's own.
        CompetitionTreeSeed.Root(context, "imo", 1);
        CompetitionTreeSeed.Root(context, "mathcomps", 100);

        // An ordinary archive round: no hosted group, and no embargo either, so the only thing that can refuse
        // its problem is the check for whether the site hosts it.
        var roundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = roundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "imo").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 7, 1),
            VisibleSince = null,
        });

        // Its problem, the one the archive tests argue without hints.
        context.Problems.Add(new Problem
        {
            Id = _archiveProblemId,
            RoundId = roundId,
            Number = 1,
            Slug = "imo-2026-1",
        });

        // Its statement and solution, so that only the missing hints refuse it.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_archiveProblemId, DocumentType.Statement, Language.EN, 1),
            SelectionSeed.NewText(_archiveProblemId, DocumentType.Solution, Language.EN, 1));

        // A second problem of the round, with hints and a solution.
        context.Problems.Add(new Problem
        {
            Id = _hintedArchiveProblemId,
            RoundId = roundId,
            Number = 2,
            Slug = "imo-2026-2",
        });

        // Its statement, solution and hints.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_hintedArchiveProblemId, DocumentType.Statement, Language.EN, 2),
            SelectionSeed.NewText(_hintedArchiveProblemId, DocumentType.Solution, Language.EN, 2),
            SelectionSeed.NewText(_hintedArchiveProblemId, DocumentType.Hints, Language.EN, 2));

        // A third problem of the round, with hints and nothing yet to reason from.
        context.Problems.Add(new Problem
        {
            Id = _hintedUnsolvedArchiveProblemId,
            RoundId = roundId,
            Number = 3,
            Slug = "imo-2026-3",
        });

        // Its statement and hints, with no solution beside them.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_hintedUnsolvedArchiveProblemId, DocumentType.Statement, Language.EN, 3),
            SelectionSeed.NewText(_hintedUnsolvedArchiveProblemId, DocumentType.Hints, Language.EN, 3));

        // An archive round still under embargo, which no hosted group runs.
        var embargoedArchiveRoundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = embargoedArchiveRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "imo-shortlist").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 7, 2),
            VisibleSince = DateTimeOffset.UtcNow.AddYears(1),
        });

        // Its problem, with hints and a solution.
        context.Problems.Add(new Problem
        {
            Id = _hintedEmbargoedArchiveProblemId,
            RoundId = embargoedArchiveRoundId,
            Number = 1,
            Slug = "imo-shortlist-2026-1",
        });

        // Its statement, solution and hints.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_hintedEmbargoedArchiveProblemId, DocumentType.Statement, Language.EN, 1),
            SelectionSeed.NewText(_hintedEmbargoedArchiveProblemId, DocumentType.Solution, Language.EN, 1),
            SelectionSeed.NewText(_hintedEmbargoedArchiveProblemId, DocumentType.Hints, Language.EN, 1));

        // A group of the site's own, running now and not out for a year, which is when its problems come out.
        var closesAt = DateTimeOffset.UtcNow.AddYears(1);
        var group = new HostedGroup
        {
            Id = Guid.CreateVersion7(),
            Slug = "mc-hosted",
            OpensAt = DateTimeOffset.UtcNow.AddDays(-1),
            ClosesAt = closesAt,
            ClockMinutes = 180,
            AllowsReentry = false,
            ProblemCount = 1,
        };
        context.HostedGroups.Add(group);

        // Its round, embargoed until the group closes.
        var hostedRoundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = hostedRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = closesAt,
            HostedGroupId = group.Id,
        });

        // And the problem the embargo cases argue, which nobody has spent an entry on. It carries a solution and
        // hints, as every hosted problem does, so the embargo cases also show hints opening nothing outside the
        // archive.
        context.Problems.Add(new Problem
        {
            Id = _embargoedProblemId,
            RoundId = hostedRoundId,
            Number = 1,
            Slug = "mathcomps-2026-1",
        });

        // Its solution and hints.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_embargoedProblemId, DocumentType.Solution, Language.EN, 1),
            SelectionSeed.NewText(_embargoedProblemId, DocumentType.Hints, Language.EN, 1));

        // A round of the proposals node: no group runs it, and its embargo has not lifted either, so a
        // problem of it reaches the entitlement rule only if the guard fails to recognise where it sits.
        var proposalsRoundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = proposalsRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps-proposals").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = closesAt,
        });

        // Its first problem, the one a student off the MathComps organization's list is refused and a preparer is
        // cleared on. Its author wrote it a solution and hints, which leave it the reviewers' alone.
        context.Problems.Add(new Problem
        {
            Id = _proposedProblemId,
            RoundId = proposalsRoundId,
            Number = 1,
            Slug = "mathcomps-proposals-2026-1",
        });

        // Its solution and hints.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_proposedProblemId, DocumentType.Solution, Language.EN, 1),
            SelectionSeed.NewText(_proposedProblemId, DocumentType.Hints, Language.EN, 1));

        // The proposal filing it in the pool.
        context.Proposals.Add(new Proposal
        {
            ProblemId = _proposedProblemId,
            OrganizationId = SelectionSeed.MathCompsId(context),
            Number = 1,
            Title = "Live proposal",
            Area = ProposalArea.Algebra,
        });

        // A second problem of the round.
        context.Problems.Add(new Problem
        {
            Id = _deletedProposalProblemId,
            RoundId = proposalsRoundId,
            Number = 2,
            Slug = "mathcomps-proposals-2026-2",
        });

        // Its proposal, deleted.
        context.Proposals.Add(new Proposal
        {
            ProblemId = _deletedProposalProblemId,
            OrganizationId = SelectionSeed.MathCompsId(context),
            Number = 2,
            Title = "Deleted proposal",
            Area = ProposalArea.Algebra,
            DeletedAt = DateTimeOffset.UtcNow,
        });

        // And a third, which no proposal files.
        context.Problems.Add(new Problem
        {
            Id = _unfiledProblemId,
            RoundId = proposalsRoundId,
            Number = 3,
            Slug = "mathcomps-proposals-2026-3",
        });

        // The olympiad.
        var olympiadId = SelectionSeed.NewOrganization(context, "olympiad");

        // The commissioner's address on the olympiad's list.
        SelectionSeed.NewMember(context, olympiadId, "commissioner@example.com", DateTimeOffset.UtcNow);

        // A fourth problem of the round.
        context.Problems.Add(new Problem
        {
            Id = _olympiadProblemId,
            RoundId = proposalsRoundId,
            Number = 4,
            Slug = "mathcomps-proposals-2026-4",
        });

        // The proposal filing it in the olympiad's pool, under the number MathComps' first proposal holds too.
        context.Proposals.Add(new Proposal
        {
            ProblemId = _olympiadProblemId,
            OrganizationId = olympiadId,
            Number = 1,
            Title = "Olympiad proposal",
            Area = ProposalArea.Algebra,
        });

        // A second round of the same group, embargoed until the same instant: the other side of every
        // scoping case.
        var neighbourRoundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = neighbourRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps-elementary").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = closesAt,
            HostedGroupId = group.Id,
        });

        // Its problem, the one every entry below is spent into the round of, with a solution and hints like the other
        // hosted one.
        context.Problems.Add(new Problem
        {
            Id = _enteredProblemId,
            RoundId = neighbourRoundId,
            Number = 1,
            Slug = "mathcomps-elementary-2026-1",
        });

        // Its solution and hints.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_enteredProblemId, DocumentType.Solution, Language.EN, 1),
            SelectionSeed.NewText(_enteredProblemId, DocumentType.Hints, Language.EN, 1));

        // Its proposal, which a problem keeps once a board finalizes it into a round, so a live proposal alone
        // must not make a hosted problem the reviewers' alone.
        context.Proposals.Add(new Proposal
        {
            ProblemId = _enteredProblemId,
            OrganizationId = SelectionSeed.MathCompsId(context),
            Number = 4,
            Title = "Picked proposal",
            Area = ProposalArea.Algebra,
        });

        // That entry, spent into the second round and no other.
        context.HostedEntries.Add(new HostedEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = _neighbourId,
            RoundId = neighbourRoundId,
            StartedAt = DateTimeOffset.UtcNow,
        });

        // And one into the same round given up for the problems, so no clock ever ran on it.
        context.HostedEntries.Add(new HostedEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = _forfeiterId,
            RoundId = neighbourRoundId,
            ForfeitedAt = DateTimeOffset.UtcNow,
        });

        // Submit changes
        await context.SaveChangesAsync();
    }
}
