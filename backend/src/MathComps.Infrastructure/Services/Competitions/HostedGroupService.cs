using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.BulkImport;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Problems;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// EF Core-backed implementation of <see cref="IHostedGroupService"/>. The declaration runs inside one
/// transaction, so it is carried out whole or not at all even where raising a competition node has to flush a
/// generation before it can descend into the next.
/// </summary>
/// <param name="dbContextFactory">Creates the context the declaration runs on.</param>
/// <param name="tree">Raises the competition node and the season a manifest's round hangs off.</param>
/// <param name="metadata">
/// The source of the taxonomy the manifest is checked against: where a path can be placed, and which node each URL
/// name addresses.
/// </param>
public sealed class HostedGroupService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    ICompetitionTreeWriter tree,
    IMetadataLocalizationService metadata)
    : IHostedGroupService
{
    /// <inheritdoc/>
    public async Task<HostedGroupDeclarationOutcome> DeclareAsync(
        HostedGroupManifest manifest, bool dryRun = false, CancellationToken cancellationToken = default)
    {
        // Everything the document alone can be wrong about, before the database is opened at all.
        EnsureManifestComplete(manifest);

        // The calendar day the group opens on, read in the offset its author wrote rather than in UTC. A window
        // opening at local midnight sits on the previous day in UTC, so taking it off the normalised instant
        // below would date every round this raises a day before the competition it runs.
        var opensOn = DateOnly.FromDateTime(manifest.OpensAt.DateTime);

        // The instants as UTC from here on. An author writes them in their own offset, and the column stores an
        // instant rather than the offset it was written in.
        manifest = manifest with
        {
            OpensAt = manifest.OpensAt.ToUniversalTime(),
            ClosesAt = manifest.ClosesAt?.ToUniversalTime(),
        };

        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Raising a node saves each generation before descending into the next, so the refusals below would
        // otherwise fire over rows already written. Nothing is committed until the very end, and a dry run never
        // commits at all.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Wait for every selection write to finish, so a board finalized into the group meanwhile is seen below and
        // no finalize moves problems into a round this declaration is releasing.
        await ProblemPositions.LockAsync(dbContext, cancellationToken);

        // The taxonomy as it stands, before this declaration stores anything.
        var committed = await metadata.ReadRegistryAsync(cancellationToken);

        // The texts the manifest gives its nodes, as the rows that will hold them.
        var texts = manifest.Rounds.SelectMany(reference => reference.Texts).ToList();

        // Refuse a URL name some other competition already has
        foreach (var text in texts)
            if (committed.FindNodePathByUrlSlug(text.UrlSlug!) is { } holder && holder != text.CompetitionPath)
                throw new HostedRoundUrlSlugClaimedException(text.UrlSlug!, text.CompetitionPath, holder);

        // The taxonomy as it will stand once the manifest's texts are stored, which none of them are yet
        var registry = committed.With(texts);

        // The competition path of each round's node
        var nodePaths = manifest.Rounds.Select(reference => reference.CompetitionPath).ToList();

        // The texts the database already holds for those nodes
        var stored = await dbContext.CompetitionTexts
            .Where(text => nodePaths.Contains(text.CompetitionPath))
            .ToListAsync(cancellationToken);

        // Each text the manifest gives, set in the database
        foreach (var wanted in texts)
        {
            // The row already holding this node's text in this language, if there is one.
            var existing = stored.FirstOrDefault(text =>
                text.CompetitionPath == wanted.CompetitionPath && text.Language == wanted.Language);

            // None yet, so the manifest puts it there.
            if (existing is null)
                dbContext.CompetitionTexts.Add(wanted);

            // Already there, so the manifest brings it into line: it owns every field outright.
            else
            {
                // The names, the URL name and the description, as the manifest writes them.
                existing.ShortName = wanted.ShortName;
                existing.FullName = wanted.FullName;
                existing.UrlSlug = wanted.UrlSlug;
                existing.Description = wanted.Description;
            }
        }

        // The rounds the manifest names, and how many of them are still to be filled.
        var rounds = new List<Round>();
        var roundsAwaitingProblems = 0;

        // Each named round again, this time against what has actually landed.
        foreach (var reference in manifest.Rounds)
        {
            // Whether the taxonomy can place the path at all: it may be unregistered, half-named, or a container
            // carrying the competitions a round should hang off instead. Asked before the node is raised, since
            // the resolver's own complaint arrives as a fault nobody can act on. The registry answers for every
            // step of the path, so a gap carries the node it sits on and the clause saying what is wrong with it.
            var unregistered = registry.ValidateTaxonomyRegistration(reference.CompetitionPath);
            if (unregistered.Count > 0)
                throw new HostedRoundPathUnplaceableException(reference.CompetitionPath, unregistered);

            // The node the round hangs off, raised when the database has not met it yet.
            var (competition, _, _) = await tree.ResolveNodeAsync(dbContext, registry, reference.CompetitionPath);

            // The season the round sits in, raised the same way a draft raises one.
            var (season, _) = await tree.GetOrCreateSeasonAsync(dbContext, reference.SeasonYear);

            // The round itself, which a draft may have raised already.
            var round = await dbContext.Rounds
                .Include(candidate => candidate.Competition)
                .FirstOrDefaultAsync(
                    candidate => candidate.CompetitionId == competition.Id && candidate.SeasonId == season.Id,
                    cancellationToken);

            // Nothing there yet, so the manifest puts it there: a competition goes on the site the day its dates
            // are decided, and the problems land on it later. Its own dates are filled in below, which is where a
            // round the manifest raised on an earlier run has them refreshed too.
            if (round is null)
            {
                round = new Round
                {
                    CompetitionId = competition.Id,
                    SeasonId = season.Id,
                    Competition = competition,
                    Date = opensOn,
                };
                dbContext.Rounds.Add(round);
            }

            // The round's problems.
            var roundProblems = dbContext.Problems.Where(problem => problem.RoundId == round.Id);

            // The numbers of the round's problems missing a statement or a solution in some language.
            var incomplete = await roundProblems
                .Where(HostedProblemTexts.IsIncomplete)
                .Select(problem => problem.Number)
                .ToListAsync(cancellationToken);

            // A hosted round can't carry a problem missing a language. An empty round has no problem to be missing
            // one, so it passes here on its own.
            if (incomplete.Count > 0)
                throw new HostedRoundProblemsIncompleteException(reference.CompetitionPath, incomplete);

            // How many problems the round holds.
            var held = await roundProblems.CountAsync(cancellationToken);

            // A round holding nothing has no draft behind it yet, so its dates are still this declaration's own to
            // write: it put the round there, and nothing has been published off it that moving them could take
            // back. The embargo below would otherwise disagree with every corrected manifest, freezing a group's
            // window the moment it was announced.
            if (held == 0)
            {
                round.Date = opensOn;
                round.VisibleSince = manifest.ClosesAt ?? DateTimeOffset.MaxValue;
            }

            // Once problems land the draft owns the embargo, and it is what actually keeps them back, so a
            // manifest disagreeing with it would promise a closing date the problems don't keep. A group that
            // never closes promises no date at all, and its rounds may carry any embargo, one that never lifts
            // included.
            else if (manifest.ClosesAt is { } closesAt && round.VisibleSince != closesAt)
                throw new HostedRoundEmbargoDisagreesException(reference.CompetitionPath, round.VisibleSince, closesAt);

            // A round is either still waiting on its problems or holding exactly the number the group announces.
            // Anything between is a draft that landed short, and the card would go on promising the full paper.
            if (held != 0 && held != manifest.ProblemCount)
                throw new HostedRoundSizeDisagreesException(reference.CompetitionPath, held, manifest.ProblemCount);

            // The round stands, so keep it.
            rounds.Add(round);

            // One still waiting on its problems, which the outcome counts.
            if (held == 0)
                roundsAwaitingProblems += 1;
        }

        // The group as it already stands, if this manifest has been applied before.
        var group = await dbContext.HostedGroups
            .FirstOrDefaultAsync(candidate => candidate.Slug == manifest.Slug, cancellationToken);

        // Whether this declaration is the one creating it.
        var created = group is null;

        // The group's key, or null when nothing stands under the slug yet.
        var groupId = group?.Id;

        // A group a selection board was finalized into holds the papers the reviewers picked, and the board reads
        // its slots off the group's rounds, so no manifest touches it again. A draft picking for it leaves it free.
        if (groupId is not null
            && await dbContext.SelectionBoards.AnyAsync(
                board => board.HostedGroupId == groupId && board.IsFinalized, cancellationToken))
            throw new HostedGroupBoardFinalizedException(manifest.Slug);

        // What the group already owes its students, read before anything moves. An entry was spent on the terms
        // and the rounds that stood when it was spent, so both stop being the manifest's to change freely.
        var entered = groupId is null
            // A group nobody has declared yet owes nothing.
            ? []
            // Every round an entry has been spent into, one row each.
            : await dbContext.HostedEntries
                .Where(entry => entry.Round.HostedGroupId == groupId)
                .Select(entry => new { entry.RoundId, entry.Round.Competition.Path })
                .Distinct()
                .ToListAsync(cancellationToken);

        // Re-running the same manifest stays free. Moving the window, the clock, the re-entry rule or the size
        // under a student already sitting it does not: a shortened clock expires one already running, a moved
        // window shuts a competition somebody is in, withdrawing re-entry strands whoever holds a second entry,
        // and a resized paper is not the one they entered.
        if (entered.Count > 0
            && (group!.OpensAt != manifest.OpensAt
                || group.ClosesAt != manifest.ClosesAt
                || group.ClockMinutes != manifest.ClockMinutes
                || group.AllowsReentry != manifest.AllowsReentry
                || group.ProblemCount != manifest.ProblemCount))
        {
            throw new HostedGroupTermsLockedException(manifest.Slug);
        }

        // The manifest's rounds that some other group already runs, by their competition path.
        var claimed = rounds
            .Where(round => round.HostedGroupId is { } owner && owner != groupId)
            .Select(round => round.Competition.Path)
            .ToList();

        // A round belongs to one group. Nothing above notices that it already belongs to another, so without this
        // a second manifest naming the same round would move it, and every clock running against the group it left
        // would silently start being read off the group it landed in.
        if (claimed.Count > 0)
            throw new HostedRoundRunByAnotherGroupException(claimed);

        // The rounds students have entered that the manifest has dropped, by their competition path.
        var stranded = entered
            .Where(spent => rounds.TrueForAll(round => round.Id != spent.RoundId))
            .Select(spent => spent.Path)
            .ToList();

        // A round the manifest no longer names is released below, and a released round's problems are closed
        // to everybody. Dropping one somebody spent an entry into would take back what they bought.
        if (stranded.Count > 0)
            throw new HostedEnteredRoundDroppedException(stranded);

        // Nothing under the slug yet, so the manifest puts it there.
        if (group is null)
        {
            // The group on the terms the manifest names.
            group = new HostedGroup
            {
                Slug = manifest.Slug,
                OpensAt = manifest.OpensAt,
                ClockMinutes = manifest.ClockMinutes,
                ClosesAt = manifest.ClosesAt,
                AllowsReentry = manifest.AllowsReentry,
                ProblemCount = manifest.ProblemCount,
            };
            dbContext.HostedGroups.Add(group);
        }

        // Already there, so the manifest brings it into line: it owns every field outright.
        else
        {
            // The window, the clock, the re-entry rule and the size, as the manifest now has them.
            group.OpensAt = manifest.OpensAt;
            group.ClockMinutes = manifest.ClockMinutes;
            group.ClosesAt = manifest.ClosesAt;
            group.AllowsReentry = manifest.AllowsReentry;
            group.ProblemCount = manifest.ProblemCount;
        }

        // Whatever the group runs today, which a corrected manifest may no longer name.
        var released = await dbContext.Rounds
            .Where(round => round.HostedGroupId == group.Id)
            .ToListAsync(cancellationToken);

        // A round the manifest has dropped is released rather than left claiming membership, so re-declaring a
        // corrected manifest is enough to fix a mistake.
        foreach (var round in released)
            round.HostedGroupId = null;

        // Set through the key rather than the navigation: a round the release above just cleared is the same
        // tracked row, and an explicitly nulled key wins over the fixup a navigation would rely on.
        foreach (var round in rounds)
            round.HostedGroupId = group.Id;

        // Every refusal above has fired by now, so a dry run already has its answer and leaves the database alone.
        if (!dryRun)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // The nodes this declaration registers, which is where a path mistyped under the special competitions or
        // under a category shows up.
        var registered = nodePaths.Where(path => !committed.IsPlaced(path)).ToList();

        // What it did, or would have done.
        return new HostedGroupDeclarationOutcome(
            group.Id, created, rounds.Count, manifest.ProblemCount, roundsAwaitingProblems, registered);
    }

    /// <summary>
    /// Refuses a manifest that cannot be carried out whatever the database holds: a field the document left out,
    /// a window that closes before it opens, a round naming a competition the site does not host, a round whose
    /// node is not fully named, two rounds wanting one URL name, or a round beside others without a level of its own.
    /// </summary>
    /// <remarks>
    /// A field the JSON never named arrives as a blank rather than as a complaint, so what a group cannot run
    /// without is checked by hand. Each of these would otherwise declare a group nobody could enter, or reach the
    /// database as a null and come back as something an author cannot act on.
    /// </remarks>
    /// <param name="manifest">The manifest to check.</param>
    /// <exception cref="HostedGroupManifestException">The document is wrong on its own terms.</exception>
    private static void EnsureManifestComplete(HostedGroupManifest manifest)
    {
        // The scalars a group cannot run without.
        if (string.IsNullOrWhiteSpace(manifest.Slug))
            throw new HostedGroupSlugMissingException();
        if (manifest.OpensAt == default)
            throw new HostedGroupOpensAtMissingException();
        if (manifest.ClockMinutes <= 0)
            throw new HostedGroupClockMissingException();
        if (manifest.ProblemCount <= 0)
            throw new HostedGroupProblemCountMissingException();

        // A window that shuts at or before it opens, so the group is never open at all.
        if (manifest.ClosesAt is { } closesAt && closesAt <= manifest.OpensAt)
            throw new HostedGroupClosesBeforeOpensException();

        // A group with no rounds runs nothing, which is a manifest somebody meant to finish.
        if (manifest.Rounds is null || manifest.Rounds.Count == 0)
            throw new HostedGroupRoundsMissingException();

        // Each named round in turn: a path is the author's to fix without the database having a say in it.
        foreach (var reference in manifest.Rounds)
        {
            // A reference naming nothing addresses no round, and the walk in the declaration would read the
            // null as a path.
            if (string.IsNullOrWhiteSpace(reference.CompetitionPath))
                throw new HostedRoundPathMissingException();

            // Outside the hosted root, so the group would be claiming rounds of somebody else's competition.
            if (!TaxonomySlugs.IsAtOrUnder(reference.CompetitionPath, HostedTaxonomy.RootSlug))
                throw new HostedRoundOutsideRootException(reference.CompetitionPath);

            // Parked problems, so a group claiming the node would enter students into a round of problems no
            // competition runs.
            if (TaxonomySlugs.IsAtOrUnder(reference.CompetitionPath, HostedTaxonomy.ProposalsPath))
                throw new HostedRoundUnderProposalsException(reference.CompetitionPath);

            // A blank year, which the declaration would otherwise raise as a season and lose to the sanity check
            // on the column, in a fault naming a constraint rather than the field the author left out.
            if (reference.SeasonYear <= 0)
                throw new HostedRoundSeasonYearMissingException(reference.CompetitionPath);

            // The names the round's node has to carry
            EnsureNamesComplete(reference);
        }

        // The first URL name two of the manifest's own nodes both want.
        var contested = manifest.Rounds
            .SelectMany(reference => reference.Names.Values
                .Select(node => (UrlSlug: node.UrlSlug!, Path: reference.CompetitionPath)))
            .Distinct()
            .GroupBy(claim => claim.UrlSlug)
            .FirstOrDefault(claims => claims.Count() > 1);

        // Two nodes of the manifest cannot share a URL name
        if (contested is not null)
            throw new HostedRoundUrlSlugClaimedException(
                contested.Key, contested.First().Path, contested.Last().Path);

        // The first round of a group of several without a level of its own: one at no level, or one at a level
        // another round runs at too. The level is what tells a group's competitions apart, so each needs its own,
        // and only a group's sole competition may go without one.
        var roundWithoutOwnLevel = manifest.Rounds.Count > 1
            ? manifest.Rounds
                .GroupBy(reference => HostedTaxonomy.CategoryOf(reference.CompetitionPath))
                .FirstOrDefault(level => level.Key is null || level.Count() > 1)
                ?.First()
            : null;

        // A competition nothing could tell apart from its siblings.
        if (roundWithoutOwnLevel is not null)
            throw new HostedRoundWithoutOwnLevelException(roundWithoutOwnLevel.CompetitionPath);
    }

    /// <summary>
    /// Refuses a round whose node is not named in every language the site is read in, or whose names would not do:
    /// a blank name, a URL name not fit for a URL, or a description missing where the node has to say what it is.
    /// </summary>
    /// <remarks>
    /// A hosted round is reached by its URL name, and a node left without a name in some language makes the
    /// competitions list throw for every visitor, so the declaration is where it is caught.
    /// </remarks>
    /// <param name="reference">The round whose node's names to check.</param>
    /// <exception cref="HostedGroupManifestException">The names are wrong on their own terms.</exception>
    private static void EnsureNamesComplete(HostedGroupRoundRef reference)
    {
        // The names, which a manifest leaving them out of the document altogether leaves null, whatever the type says.
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        var names = reference.Names is null ? new Dictionary<Language, LocalizedNode>() : reference.Names;

        // The languages the node has no names in.
        var unnamed = Enum.GetValues<Language>().Where(language => !names.ContainsKey(language)).ToList();

        // Each language has to say something.
        if (unnamed.Count > 0)
            throw new HostedRoundNamesMissingException(reference.CompetitionPath, unnamed);

        // Each language in turn.
        foreach (var (language, node) in names)
        {
            // A short name, which nothing can stand in for
            if (string.IsNullOrWhiteSpace(node.ShortName))
                throw new HostedRoundShortNameBlankException(reference.CompetitionPath, language);

            // A full name, likewise
            if (string.IsNullOrWhiteSpace(node.FullName))
                throw new HostedRoundFullNameBlankException(reference.CompetitionPath, language);

            // A URL name, likewise
            if (string.IsNullOrWhiteSpace(node.UrlSlug))
                throw new HostedRoundUrlSlugBlankException(reference.CompetitionPath, language);

            // A name a URL can carry.
            if (!TaxonomySlugs.IsUrlSlug(node.UrlSlug))
                throw new HostedRoundUrlSlugMalformedException(reference.CompetitionPath, language);
        }

        // The languages the node says nothing about itself in.
        var undescribed = names
            .Where(named => string.IsNullOrWhiteSpace(named.Value.Description))
            .Select(named => named.Key)
            .ToList();

        // Whether the node sits under the special competitions
        var isSpecial = TaxonomySlugs.IsAtOrUnder(reference.CompetitionPath, HostedTaxonomy.SpecialPath);

        // A competition under the special competitions has to say what it is, since its name alone does not. Any
        // other node describes itself in every language or in none.
        if (undescribed.Count > 0 && (isSpecial || undescribed.Count < names.Count))
            throw new HostedRoundDescriptionMissingException(reference.CompetitionPath, undescribed);
    }
}
