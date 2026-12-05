using System.Net.Mime;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Services.Ai;
using MathComps.Infrastructure.Services.Defense;
using MathComps.Infrastructure.Services.Defense.Content;
using MathComps.Infrastructure.Services.Defense.Dtos;
using MathComps.Infrastructure.Services.Defense.Engine;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Moq;
using MsOptions = Microsoft.Extensions.Options.Options;
using ExaminerEngine = MathComps.Infrastructure.Services.Defense.Engine.Examiner;
using Regex = System.Text.RegularExpressions.Regex;
using RegexOptions = System.Text.RegularExpressions.RegexOptions;

namespace MathComps.Infrastructure.Tests.Defense;

/// <summary>
/// Tests the examiner loop's guard dispatch through its public entry points with a fake chat caller: every guard runs
/// on every reply, a flagged guard triggers regeneration — re-verified each time and capped, so a persistent flaw ships
/// after the cap — a revision carries the specific correction back to the generator behind the turn so far, a language
/// switch and a guessed gender are sent back for a rewrite but never cost the reply its content, the turn sums the cost
/// and tokens of every call it made, a reply already written is judged the way a drafted one is, and every step but
/// the language check reads the candidate's drawings beside the text they came with.
/// </summary>
public class ExaminerTests
{
    /// <summary>
    /// The revision cap every test runs the loop under.
    /// </summary>
    private const int RevisionCap = 2;

    /// <summary>
    /// The model the fake caller reports as having answered. Deliberately not the model the steps are configured
    /// with, so a recorded call naming this one proves the routing was read off the reply.
    /// </summary>
    private const string ServedModel = "served-model";

    /// <summary>
    /// The model every step is configured to route to.
    /// </summary>
    private const string ConfiguredModel = "test-model";

    /// <summary>
    /// Every turn runs each guard independently: a clean reply is judged once by every guard, with nothing revised, and
    /// the shipped draft records the generate call followed by each guard's.
    /// </summary>
    [Fact]
    public async Task Every_guard_runs_on_every_turn()
    {
        // A reply cleared by every guard.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.");
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generate and every guard each ran once; nothing was revised.
        VerifyTextStepCalled(caller, Times.Once());
        VerifyStepCalled<MathCheckResult>(caller, Times.Once());
        VerifyStepCalled<LeakCheckResult>(caller, Times.Once());
        VerifyStepCalled<LanguageCheckResult>(caller, Times.Once());
        VerifyStepCalled<RouteCheckResult>(caller, Times.Once());
        Assert.True(outcome.Shipped.MathCheck.Holds);
        Assert.False(outcome.Shipped.LeakCheck.Leaks);
        Assert.False(outcome.Shipped.LanguageCheck.SwitchesLanguage);
        Assert.False(outcome.Shipped.RouteCheck.TakesOver);
        Assert.Equal(0, outcome.Revisions);

        // Every step a turn runs, generate first and the guards in the order they start.
        ExaminerStep[] steps =
            [ExaminerStep.Generate, ExaminerStep.MathCheck, ExaminerStep.LeakCheck, ExaminerStep.LanguageCheck,
                ExaminerStep.RouteCheck];

        // The shipped draft records a call for each of them, in that order.
        Assert.Equal(steps, outcome.Shipped.Calls.Select(call => call.Step));
    }

    /// <summary>
    /// A reply written with bracket math delimiters ships in dollars: the generator is free to reach for
    /// <c>\(…\)</c>, and what leaves the loop is what a reader's renderer can display.
    /// </summary>
    [Fact]
    public async Task A_reply_ships_with_its_bracket_math_normalized()
    {
        // A reply whose math is bracket-delimited, cleared by every guard.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, @"Why is \(p^2+1\) not divisible by \[q\]?");
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Both delimiter shapes came out in dollars.
        Assert.Equal("Why is $p^2+1$ not divisible by $$q$$?", outcome.Shipped.Reply);
    }

    /// <summary>
    /// A failed math-check regenerates the reply, re-verifies the fresh attempt, and stops once the fix holds — the
    /// emitted reply is the regenerated one with a clean verdict and a revision count of one.
    /// </summary>
    [Fact]
    public async Task A_failed_math_check_regenerates_and_re_verifies_until_it_holds()
    {
        // A first reply the math-check rejects, then a regenerated one the loop should emit.
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("first reply."))
            .ReturnsAsync(Result("revised reply."));
        caller.SetupSequence(mock => mock.CompleteAsync<MathCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanMath() with
            {
                Holds = false,
                Correction = "the bound is at most 1/2, not strictly less",
            }))
            .ReturnsAsync(Result(CleanMath()));
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generate and math-check each ran twice (the re-verify), the emitted reply is the regenerated one, and it
        // ships with one revision and a now-clean verdict.
        VerifyTextStepCalled(caller, Times.Exactly(2));
        VerifyStepCalled<MathCheckResult>(caller, Times.Exactly(2));
        Assert.Equal(1, outcome.Revisions);
        Assert.Equal("revised reply.", outcome.Shipped.Reply);
        Assert.True(outcome.Shipped.MathCheck.Holds);

        // A recovered revision is a normal ship, not the cap's fallback.
        Assert.False(outcome.SafeFallback);
    }

    /// <summary>
    /// A reply whose wrong claim survives every revision ships the holding fallback after the cap, like a persistent
    /// leak: a false claim from the examiner can't be taken back once the candidate has read it.
    /// </summary>
    [Fact]
    public async Task A_persistent_wrong_claim_ships_the_constrained_fallback_after_the_cap()
    {
        // A reply whose claim always fails the math-check, however often it's regenerated. Each generate request is
        // captured.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("a reply."));
        SetupStep(caller, CleanMath() with { Holds = false, Correction = "the bound is at most 1/2" });
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // The fallback shipped after the cap, still carrying the failed verdict.
        Assert.Equal(RevisionCap + 1, outcome.Revisions);
        Assert.True(outcome.SafeFallback);
        Assert.False(outcome.Shipped.MathCheck.Holds);

        // It ran under the holding note.
        Assert.Contains("minimal holding reply", generateRequests[^1].SystemPrompt);
    }

    /// <summary>
    /// A detected leak regenerates the reply and re-verifies it; a clean re-check stops the loop at one revision, with
    /// the math-check running alongside on every attempt.
    /// </summary>
    [Fact]
    public async Task A_detected_leak_regenerates_and_re_verifies_until_clean()
    {
        // A reply the leak-check catches leaking, then clears on the fresh attempt; the math-check stays clean.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.");
        SetupStep(caller, CleanMath());
        caller.SetupSequence(mock => mock.CompleteAsync<LeakCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLeak() with { Leaks = true, WhatLeaked = "named the two-corners counterexample" }))
            .ReturnsAsync(Result(CleanLeak()));
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generate, leak-check, and math-check each ran twice; the reply ships clean after one revision.
        VerifyTextStepCalled(caller, Times.Exactly(2));
        VerifyStepCalled<LeakCheckResult>(caller, Times.Exactly(2));
        VerifyStepCalled<MathCheckResult>(caller, Times.Exactly(2));
        Assert.Equal(1, outcome.Revisions);
        Assert.False(outcome.Shipped.LeakCheck.Leaks);
    }

    /// <summary>
    /// A reply the leak-check keeps flagging burns through the revision cap, then ships the constrained fallback
    /// generated under the safe note instead of the dirty draft — still carrying its flagged verdict, so the trace
    /// shows what happened.
    /// </summary>
    [Fact]
    public async Task A_persistent_leak_ships_the_constrained_fallback_after_the_cap()
    {
        // A reply that always leaks, no matter how many times it's regenerated; the math-check stays clean
        // throughout. Each generate call's request is captured as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("a reply."));
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak() with { Leaks = true, WhatLeaked = "still gives away the counterexample" });
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generate ran the initial attempt, the capped revisions, and the fallback on top.
        VerifyTextStepCalled(caller, Times.Exactly(RevisionCap + 2));

        // The fallback shipped, counted like a regeneration and still carrying the flagged verdict.
        Assert.Equal(RevisionCap + 1, outcome.Revisions);
        Assert.True(outcome.SafeFallback);
        Assert.True(outcome.Shipped.LeakCheck.Leaks);

        // The last generate ran under the safe note, not another correction.
        Assert.Contains("minimal holding reply", generateRequests[^1].SystemPrompt);
    }

    /// <summary>
    /// A reply that ends the examination while a step is still owed regenerates under the early-close note, carrying
    /// what the math-check found unargued, and the loop stops once the fresh attempt asks on instead.
    /// </summary>
    [Fact]
    public async Task An_early_close_regenerates_under_a_note_naming_what_is_still_owed()
    {
        // Capture each generate call's request as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("ending reply."))
            .ReturnsAsync(Result("a question about the pairing."));

        // The first attempt ends on a solution still owing a step; the second asks on.
        caller.SetupSequence(mock => mock.CompleteAsync<MathCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanMath() with { Closes = true, Owed = "why the pairing gives equal counts" }))
            .ReturnsAsync(Result(CleanMath()));
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // It regenerated once and shipped the question with no flag left.
        Assert.Equal(1, outcome.Revisions);
        Assert.Equal("a question about the pairing.", outcome.Shipped.Reply);
        Assert.False(outcome.Shipped.MathCheck.ClosesEarly);

        // The regenerate's prompt carried the early-close note and what is still owed.
        Assert.Contains("Still unargued: why the pairing gives equal counts.", generateRequests[1].SystemPrompt);
    }

    /// <summary>
    /// A reply that keeps ending while a step is owed burns through the revision cap and ships the holding fallback,
    /// like a wrong claim: an ending nobody earned must not reach the candidate.
    /// </summary>
    [Fact]
    public async Task A_persistent_early_close_ships_the_constrained_fallback_after_the_cap()
    {
        // A reply that always ends early, however often it's regenerated. Each generate request is captured.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("ending reply."));
        SetupStep(caller, CleanMath() with { Closes = true });
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // The fallback shipped after the cap, still carrying the early-close verdict.
        Assert.Equal(RevisionCap + 1, outcome.Revisions);
        Assert.True(outcome.SafeFallback);
        Assert.True(outcome.Shipped.MathCheck.ClosesEarly);

        // It ran under the holding note.
        Assert.Contains("minimal holding reply", generateRequests[^1].SystemPrompt);
    }

    /// <summary>
    /// A draft on a solution the math-check calls complete ships as drafted, whether it ends the examination or asks
    /// on. The question goes out too, because that verdict is wrong often enough that acting on it would end
    /// conversations on a gap.
    /// </summary>
    /// <param name="closes">Whether the draft ends the examination.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_draft_on_a_complete_solution_ships_whether_or_not_it_ends(bool closes)
    {
        // A draft every guard clears, on a solution the math-check finds complete.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.");
        SetupStep(caller, CleanMath() with { Closes = closes, Complete = true, Owed = "" });
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // The draft shipped as it was.
        Assert.Equal(0, outcome.Revisions);
    }

    /// <summary>
    /// An ending the math-check calls premature while naming nothing still owed ships as drafted, recorded as an ending
    /// on a complete solution. The owed list is what the completeness verdict is decided from, and an early-close retry
    /// would have no step to ask about.
    /// </summary>
    [Fact]
    public async Task An_ending_on_a_solution_owing_nothing_ships_whatever_the_completeness_verdict_says()
    {
        // An ending every guard clears, which the math-check calls incomplete while listing nothing owed.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.");
        SetupStep(caller, CleanMath() with { Closes = true, Complete = false, Owed = "" });
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // The ending shipped as it was, its solution recorded complete.
        Assert.Equal(0, outcome.Revisions);
        Assert.True(outcome.Shipped.MathCheck.Complete);
    }

    /// <summary>
    /// A reply that drifted out of the candidate's language regenerates under a note pointing the generator back at
    /// the language the candidate writes in, and the loop stops once the fresh attempt comes back in it. The note
    /// withholds the language the checker named on purpose: between two close languages that label can be wrong, and
    /// feeding a wrong one back would push the generator into the very switch the note exists to undo.
    /// </summary>
    [Fact]
    public async Task A_switched_language_regenerates_under_a_note_pointing_at_the_candidates_language()
    {
        // Capture each generate call's request as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("eine Frage."))
            .ReturnsAsync(Result("a question."));

        // The reference guards stay clean; the language check catches the first attempt in the wrong language, then
        // clears.
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        caller.SetupSequence(mock => mock.CompleteAsync<LanguageCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLanguage() with { SwitchesLanguage = true, CandidateLanguage = "Slovak" }))
            .ReturnsAsync(Result(CleanLanguage()));
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // It regenerated exactly once and shipped the attempt that came back in the right language.
        Assert.Equal(1, outcome.Revisions);
        Assert.Equal("a question.", outcome.Shipped.Reply);
        Assert.False(outcome.Shipped.LanguageCheck.SwitchesLanguage);

        // The regenerate's prompt sent it back to the language the candidate writes in...
        Assert.Contains("isn't in the language the student is writing in", generateRequests[1].SystemPrompt);

        // ...and carried none of the checker's own guess at what that language is.
        Assert.DoesNotContain("Slovak", generateRequests[1].SystemPrompt);
    }

    /// <summary>
    /// A reply that keeps drifting out of the candidate's language burns through the revision cap and then ships as it
    /// stands. The fallback would trade a sharp question for a claim-less holding one, and a challenge in the wrong
    /// language still carries the exam forward where a content-free retreat doesn't.
    /// </summary>
    [Fact]
    public async Task A_persistent_language_switch_ships_the_drifted_reply_without_the_fallback()
    {
        // A reply that always comes back in another language, clean on every other count.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "eine Frage.");
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage() with { SwitchesLanguage = true, CandidateLanguage = "Slovak" });
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generate ran the initial attempt and the capped revisions, with no fallback generation on top.
        VerifyTextStepCalled(caller, Times.Exactly(RevisionCap + 1));

        // The drifted reply itself shipped, still carrying the flagged verdict.
        Assert.Equal(RevisionCap, outcome.Revisions);
        Assert.False(outcome.SafeFallback);
        Assert.True(outcome.Shipped.LanguageCheck.SwitchesLanguage);
        Assert.Equal("eine Frage.", outcome.Shipped.Reply);
    }

    /// <summary>
    /// A reply that decides whether the candidate is a man or a woman is sent back to be written without the word.
    /// The instruction names neither the form the reply picked nor the language it picked it in: told which one it
    /// used, the generator would simply swap in the other, which is the same guess the instruction exists to undo. The
    /// draft itself is shown above the instruction, so the word is hers to find.
    /// </summary>
    [Fact]
    public async Task A_gendered_reply_regenerates_under_a_note_naming_no_form_of_its_own()
    {
        // Capture each generate call's request as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("Ukázal si to pekne, čo ďalej?"))
            .ReturnsAsync(Result("To vychádza pekne, čo ďalej?"));

        // The reference guards stay clean; the language check catches the guessed gender once, then clears.
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        caller.SetupSequence(mock => mock.CompleteAsync<LanguageCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLanguage() with { GendersTheReader = true, CandidateLanguage = "Slovak" }))
            .ReturnsAsync(Result(CleanLanguage()));
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // It regenerated exactly once and shipped the attempt that assumes nothing.
        Assert.Equal(1, outcome.Revisions);
        Assert.Equal("To vychádza pekne, čo ďalej?", outcome.Shipped.Reply);
        Assert.False(outcome.Shipped.LanguageCheck.GendersTheReader);

        // The regenerate's prompt said what the reply had assumed...
        Assert.Contains("man or a woman", generateRequests[1].SystemPrompt);

        // ...and never handed back the language the checker named.
        Assert.DoesNotContain("Slovak", generateRequests[1].SystemPrompt);
    }

    /// <summary>
    /// A reply that keeps deciding the candidate's gender burns through the revision cap and then ships as it stands,
    /// the same trade the language switch takes: one word aimed at the wrong person costs less than retreating to a
    /// holding reply that asks nothing.
    /// </summary>
    [Fact]
    public async Task A_persistent_gendered_reply_ships_without_the_fallback()
    {
        // A reply that always comes back gendered, clean on every other count.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "Ukázal si to pekne, čo ďalej?");
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage() with { GendersTheReader = true, CandidateLanguage = "Slovak" });
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generate ran the initial attempt and the capped revisions, with no fallback generation on top.
        VerifyTextStepCalled(caller, Times.Exactly(RevisionCap + 1));

        // The gendered reply itself shipped, still carrying the flagged verdict.
        Assert.Equal(RevisionCap, outcome.Revisions);
        Assert.False(outcome.SafeFallback);
        Assert.True(outcome.Shipped.LanguageCheck.GendersTheReader);
    }

    /// <summary>
    /// A takeover regenerates under a note naming the candidate's own work.
    /// </summary>
    [Fact]
    public async Task A_takeover_regenerates_under_a_note_naming_the_candidates_own_work()
    {
        // The captured generation requests.
        var generateRequests = new List<ChatCallRequest>();

        // The scripted chat caller.
        var caller = new Mock<ILlmChatCaller>();

        // A takeover followed by a question about the candidate's list.
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("what must hold for the last digit?"))
            .ReturnsAsync(Result("read me the ones on your list ending in four."));

        // The other guards clear each draft.
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());

        // The route check flags the takeover and clears the revision.
        caller.SetupSequence(mock => mock.CompleteAsync<RouteCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanRoute() with
            {
                Taken = "",
                Restates = "a number is even exactly when its last digit is",
                TakesOver = true,
            }))
            .ReturnsAsync(Result(CleanRoute()));

        // Run the turn.
        var outcome = await RunAsync(caller);

        // One revision ships the reply about the candidate's list.
        Assert.Equal(1, outcome.Revisions);
        Assert.Equal("read me the ones on your list ending in four.", outcome.Shipped.Reply);
        Assert.False(outcome.Shipped.RouteCheck.TakesOver);

        // The revision instruction names the candidate's own work.
        Assert.Contains("listed every case and counted.", generateRequests[1].SystemPrompt);
    }

    /// <summary>
    /// A persistent takeover ships the last draft after exhausting the revision cap.
    /// </summary>
    [Fact]
    public async Task A_persistent_takeover_ships_the_reply_without_the_fallback()
    {
        // The scripted chat caller.
        var caller = new Mock<ILlmChatCaller>();

        // A reply that always leaves the candidate's argument.
        SetupTextStep(caller, "what must hold for the last digit?");

        // The other guards clear each draft.
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());

        // The route check flags every draft.
        SetupStep(caller, CleanRoute() with { Taken = "", Restates = "the last digit is even", TakesOver = true });

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Generation stops after the initial attempt and the capped revisions.
        VerifyTextStepCalled(caller, Times.Exactly(RevisionCap + 1));

        // The reply itself shipped, still carrying the flagged verdict.
        Assert.Equal(RevisionCap, outcome.Revisions);
        Assert.False(outcome.SafeFallback);
        Assert.True(outcome.Shipped.RouteCheck.TakesOver);
    }

    /// <summary>
    /// A reply that trips the math-check and the leak-check at once feeds both corrections back into the
    /// regeneration: the first attempt carries no revision note, and the regenerate's prompt names the wrong claim
    /// and the leak together.
    /// </summary>
    [Fact]
    public async Task A_reply_tripping_both_guards_feeds_both_corrections_into_the_regeneration()
    {
        // Capture each generate call's request as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("first reply."))
            .ReturnsAsync(Result("revised reply."));

        // The first attempt fails the math-check and leaks; the regenerate clears both.
        caller.SetupSequence(mock => mock.CompleteAsync<MathCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanMath() with { Holds = false, Correction = "the bound is at most 1/2" }))
            .ReturnsAsync(Result(CleanMath()));
        caller.SetupSequence(mock => mock.CompleteAsync<LeakCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLeak() with { Leaks = true, WhatLeaked = "named the two-corners counterexample" }))
            .ReturnsAsync(Result(CleanLeak()));
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // It regenerated exactly once, ending clean on both of them.
        Assert.Equal(1, outcome.Revisions);

        // The first generate carried no revision note.
        Assert.Equal(2, generateRequests.Count);
        Assert.DoesNotContain("fix this", generateRequests[0].SystemPrompt);

        // The regenerate carried both the math correction and the leak, so the generator knows every flaw to fix,
        // each closed off from the instruction that follows it — a guard writes a phrase and punctuates it or not
        // as it pleases, so the note can't assume it did.
        Assert.Contains("the bound is at most 1/2. Fix it.", generateRequests[1].SystemPrompt);
        Assert.Contains("named the two-corners counterexample. Redo the reply", generateRequests[1].SystemPrompt);
    }

    /// <summary>
    /// A retry shows the generator the turn so far: every earlier draft in order, each with every check's verdict on
    /// it, passes included, and then the revision instruction. The last draft lists only its passes, because the
    /// instruction is built from its flags and states them, and saying each flag twice adds nothing. The first draft is
    /// written blind, and the attempt records only the instruction, since the drafts are recorded as attempts of their
    /// own.
    /// </summary>
    [Fact]
    public async Task A_retry_shows_every_earlier_draft_with_every_checks_verdict_before_the_fix()
    {
        // A turn whose first three drafts are all sent back.
        var (outcome, requests) = await RunFlaggedTurnAsync();

        // The first draft was written with no history.
        Assert.DoesNotContain("turn", requests[0].SystemPrompt);

        // The third try ends on the first two drafts in order: every check's verdict under the first, only the passes
        // under the second, and then the instruction it was generated under, which states the second's flags.
        Assert.EndsWith($"""
            turn draft 1 first draft math-wrong-claim the bound is at most 1/2.
            leak-passed
            language-gendered
            route-passed

            draft 2 second draft math-passed
            language-passed {outcome.Attempts[2].RevisionNote}
            """, requests[2].SystemPrompt);

        // An attempt records the instruction alone.
        Assert.Equal("", outcome.Attempts[0].RevisionNote);
        Assert.DoesNotContain("draft 1", outcome.Attempts[2].RevisionNote);
        Assert.DoesNotContain("second draft", outcome.Attempts[2].RevisionNote);
    }

    /// <summary>
    /// The holding fallback is a retry too, so it is written with the whole turn in front of it, the last flagged draft
    /// included.
    /// </summary>
    [Fact]
    public async Task The_fallback_is_written_with_the_whole_turn_in_front_of_it()
    {
        // A turn whose first three drafts are all sent back, so the cap runs out and the fallback is written.
        var (outcome, requests) = await RunFlaggedTurnAsync();

        // The fallback ends on all three drafts in order, then the holding instruction it was generated under.
        Assert.True(outcome.SafeFallback);
        Assert.EndsWith($"""
            turn draft 1 first draft math-wrong-claim the bound is at most 1/2.
            leak-passed
            language-gendered
            route-passed

            draft 2 second draft math-passed
            leak-gave-away the pairing.
            language-passed
            route-took-over listed every case and counted.

            draft 3 third draft math-passed
            leak-gave-away the pairing again.
            language-passed
            route-took-over listed every case and counted. {outcome.Attempts[3].RevisionNote}
            """, requests[3].SystemPrompt);

        // The fallback records the holding instruction alone.
        Assert.Contains("minimal holding reply", outcome.Attempts[3].RevisionNote);
        Assert.DoesNotContain("draft 1", outcome.Attempts[3].RevisionNote);
    }

    /// <summary>
    /// Every flaw a check can raise has its own line in the history, and a draft that raised them all passes nothing.
    /// It shows its flags as the last draft too, since with no check passed it would otherwise stand over nothing.
    /// </summary>
    [Fact]
    public async Task Every_flaw_a_check_can_raise_has_its_line_in_the_history()
    {
        // Capture each generate call's request as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("a draft with everything wrong."))
            .ReturnsAsync(Result("a draft that leaks."))
            .ReturnsAsync(Result("a clean draft."));

        // The first draft trips every flag every check has, the second only leaks, and the third clears them all.
        caller.SetupSequence(mock => mock.CompleteAsync<MathCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanMath() with
            {
                Holds = false,
                Correction = "the bound is at most 1/2",
                Closes = true,
                Owed = "why the pairing covers every block",
            }))
            .ReturnsAsync(Result(CleanMath()))
            .ReturnsAsync(Result(CleanMath()));
        caller.SetupSequence(mock => mock.CompleteAsync<LeakCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLeak() with { Leaks = true, WhatLeaked = "the pairing" }))
            .ReturnsAsync(Result(CleanLeak() with { Leaks = true, WhatLeaked = "the pairing again" }))
            .ReturnsAsync(Result(CleanLeak()));
        caller.SetupSequence(mock => mock.CompleteAsync<LanguageCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLanguage() with { SwitchesLanguage = true, GendersTheReader = true }))
            .ReturnsAsync(Result(CleanLanguage()))
            .ReturnsAsync(Result(CleanLanguage()));
        caller.SetupSequence(mock => mock.CompleteAsync<RouteCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanRoute() with { TakesOver = true }))
            .ReturnsAsync(Result(CleanRoute()))
            .ReturnsAsync(Result(CleanRoute()));

        // Run the turn.
        await RunAsync(caller, turnSoFarNote: MarkedTurnSoFar());

        // The second try shows that draft as the last one, its flags still listed above the instruction.
        Assert.Contains("""
            draft 1 a draft with everything wrong. math-wrong-claim the bound is at most 1/2.
            math-ended-early why the pairing covers every block.
            leak-gave-away the pairing.
            language-switched
            language-gendered
            route-took-over listed every case and counted.
            """, generateRequests[1].SystemPrompt);

        // The third try shows the first draft with a line for each of the six flaws, and none saying a check passed.
        Assert.Contains("""
            draft 1 a draft with everything wrong. math-wrong-claim the bound is at most 1/2.
            math-ended-early why the pairing covers every block.
            leak-gave-away the pairing.
            language-switched
            language-gendered
            route-took-over listed every case and counted.

            draft 2
            """, generateRequests[2].SystemPrompt);
    }

    /// <summary>
    /// A turn-so-far note missing a section, holding one the engine never reads or one twice, dropping a placeholder or
    /// carrying text above its first section is refused rather than run. Each would keep part of the note or of the
    /// history out of every retry, and nothing downstream would flag it.
    /// </summary>
    [Fact]
    public async Task A_turn_so_far_note_that_would_drop_part_of_the_history_is_refused()
    {
        // The section the engine reads under a name it doesn't know, which leaves one missing and one stray.
        await RefusedNoteAsync<ExaminerNoteMissingSectionException>(
            turnSoFarNote: MarkedTurnSoFar().Replace("[math-passed]", "[math-pass]"));

        // A section the engine never reads.
        await RefusedNoteAsync<ExaminerNoteUnreadSectionException>(
            turnSoFarNote: MarkedTurnSoFar() + "\n\n[spare]\nnothing reads this");

        // A section the engine never reads, under a capitalized name.
        await RefusedNoteAsync<ExaminerNoteUnreadSectionException>(
            turnSoFarNote: MarkedTurnSoFar() + "\n\n[Spare]\nnothing reads this");

        // A section the engine reads, written twice.
        await RefusedNoteAsync<ExaminerNoteRepeatedSectionException>(
            turnSoFarNote: MarkedTurnSoFar() + "\n\n[leak-passed]\nleak-passed");

        // A draft section without the draft's own text.
        await RefusedNoteAsync<ExaminerNoteMissingPlaceholderException>(
            turnSoFarNote: MarkedTurnSoFar().Replace(" {reply}", ""));

        // Text above the first section, which no section carries.
        await RefusedNoteAsync<ExaminerNoteTextAboveFirstSectionException>(
            turnSoFarNote: "a preamble nothing reads\n\n" + MarkedTurnSoFar());
    }

    /// <summary>
    /// A literal placeholder token embedded in the problem's own text (e.g. a candidate quoting <c>{reference}</c>
    /// verbatim) survives prompt-filling untouched — it must not be re-expanded into the actual reference solution.
    /// </summary>
    [Fact]
    public async Task A_literal_placeholder_token_in_the_problem_is_not_re_expanded()
    {
        // The problem statement literally quotes "{reference}" — filling must not expand it.
        var problem = "Show that the token {reference} appears verbatim in this statement.";
        var reference = "SECRET-REFERENCE-TEXT";

        // Capture the generate call's request as it lands.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("a reply."));
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // A minimal transcript ending on a candidate turn.
        var transcript = Transcript.Parse("## Candidate\n\nmy defense");

        // Run one turn under throwaway prompt templates against the custom problem and reference.
        await WithTempSettingsAsync(async settings =>
        {
            // Build the examiner over the fake caller.
            var examiner = new ExaminerEngine(caller.Object, MsOptions.Create(settings));

            // Run the turn.
            await examiner.NextReplyAsync(
                new ExaminerInput(problem, reference, transcript), new ModelUsageAccumulator());

            // The bool is ignored — the captured prompt is what the assertions inspect.
            return true;
        });

        // The literal token inside the problem's own text survives untouched...
        Assert.Contains("the token {reference} appears verbatim", generateRequests[0].SystemPrompt);

        // ...while the template's real {reference} placeholder still got filled with the reference solution.
        Assert.Contains(reference, generateRequests[0].SystemPrompt);
    }

    /// <summary>
    /// Wordings that would put the examiner's internal framing into a reply the student reads. She is framed as an
    /// oral-exam examiner because that is what makes her probe rather than explain, but the surface calls her a tutor
    /// on a handout and an opponent in a competition, so the word belongs to the framing and not to her voice.
    /// </summary>
    private static readonly string[] _framingLeaks =
        ["end the exam", "close the exam", "AI examiner on MathComps"];

    /// <summary>
    /// The shipped generate prompt carries none of those wordings, which is what keeps a leak of this kind out of a
    /// transcript nobody is diffing.
    /// </summary>
    [Fact]
    public void The_shipped_generate_prompt_never_scripts_the_framing_into_a_reply()
    {
        // The production prompt, read from where the build puts it.
        var prompt = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", "generate.txt"));

        // None of the wordings that would reach the candidate.
        foreach (var leak in _framingLeaks)
            Assert.DoesNotContain(leak, prompt);
    }

    /// <summary>
    /// Neither do the notes the engine writes itself. The early-close note lands on a turn that tried to end, and the
    /// fallback note ships with no guard able to reject it.
    /// </summary>
    [Fact]
    public async Task The_notes_that_land_on_a_close_never_script_the_framing_into_a_reply()
    {
        // A draft that keeps ending early, so the run walks the revision notes and then the fallback.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("ends too soon."));
        SetupStep(caller, CleanMath() with { Closes = true });
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        await RunAsync(caller);

        // Every note the run wrote, the fallback's included.
        foreach (var request in generateRequests)
            foreach (var leak in _framingLeaks)
                Assert.DoesNotContain(leak, request.SystemPrompt);
    }

    /// <summary>
    /// A reference carrying the author's hints reaches the generator with the shipped guidance for using them. The
    /// builder writes that section and the loop keys the guidance off it, so this is the only test running that
    /// path: drop either end and a stuck candidate's earned help goes silently ungoverned.
    /// </summary>
    [Fact]
    public async Task A_reference_carrying_the_authors_hints_reaches_the_generator_with_the_guidance_for_them()
    {
        // A clean turn, capturing what the generator was told.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("a question."));
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // The reference the site builds for a problem whose author wrote a hint ladder.
        var reference = DefenseReferenceBuilder.BuildReference(
            new DefenseProblemContent("statement", "reference", ["first stage", "second stage"], GradingNote: null));

        // Run the turn against that reference.
        await RunAsync(caller, reference);

        // The shipped guidance for using the author's hints.
        var guidance = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Prompts", "Notes", "author-hints.txt")).Trim();

        // The guidance reached the generator, alongside the hints themselves.
        Assert.Contains(guidance, generateRequests[0].SystemPrompt);
        Assert.Contains("first stage", generateRequests[0].SystemPrompt);
        Assert.Contains("second stage", generateRequests[0].SystemPrompt);
    }

    /// <summary>
    /// A reference with no author's hints leaves the guidance for using them out, so the examiner is never told to
    /// pitch help at
    /// stages the problem carries none of.
    /// </summary>
    [Fact]
    public async Task A_reference_without_the_authors_hints_leaves_the_guidance_out()
    {
        // A clean turn, capturing what the generator was told.
        var generateRequests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.Setup(mock => mock.CompleteTextAsync(
                Capture.In(generateRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("a question."));
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // The reference a problem with no hints gets, which the builder hands back untouched.
        var reference = DefenseReferenceBuilder.BuildReference(
            new DefenseProblemContent("statement", "reference", [], GradingNote: null));

        // Run the turn against that reference.
        await RunAsync(caller, reference);

        // The shipped guidance, which this turn had no reason to carry.
        var guidance = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Prompts", "Notes", "author-hints.txt")).Trim();

        // The guidance stayed out of the prompt.
        Assert.DoesNotContain(guidance, generateRequests[0].SystemPrompt);
    }

    /// <summary>
    /// A note carrying a placeholder the engine never fills is refused rather than read. Nothing downstream would
    /// flag it: the fill leaves an unknown token alone, so the braces would ship to the model inside the examiner's
    /// own instructions.
    /// </summary>
    [Fact]
    public Task A_note_carrying_a_placeholder_nothing_fills_is_refused() =>
        // Run the turn under a note whose token is a typo of the one the engine fills. The note lacks the real
        // token too, so only the refusal's type says which of the two it was refused for.
        RefusedNoteAsync<ExaminerNoteUnfilledPlaceholderException>(
            "You gave away too much: {what_leakd} Redo the reply.");

    /// <summary>
    /// An empty note is refused. The revision note is the one that costs: it would still read as a note, so every
    /// flagged draft would be sent back and the whole revision cap spent under no instruction.
    /// </summary>
    [Fact]
    public Task An_empty_note_is_refused() =>
        // Run the turn under a note holding nothing but whitespace. The note lacks its placeholder too, so only the
        // refusal's type says which of the two it was refused for.
        RefusedNoteAsync<ExaminerNoteEmptyException>("   \n  ");

    /// <summary>
    /// The turn's outcome sums the cost and tokens of every model call it made — the generate step and every guard on
    /// a clean turn — so a caller can price the turn from a single figure.
    /// </summary>
    [Fact]
    public async Task Turn_sums_cost_and_tokens_across_all_calls()
    {
        // Each call a clean turn makes reports its own cost and token usage.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.", cost: 0.01m, promptTokens: 100, completionTokens: 20);
        SetupStep(caller, CleanMath(), cost: 0.02m, promptTokens: 200, completionTokens: 30);
        SetupStep(caller, CleanLeak(), cost: 0.03m, promptTokens: 300, completionTokens: 40);
        SetupStep(caller, CleanLanguage(), cost: 0.04m, promptTokens: 400, completionTokens: 50);
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // The outcome carries the summed spend and tokens of every call.
        Assert.Equal(0.10m, outcome.Usage.Cost);
        Assert.Equal(1000, outcome.Usage.PromptTokens);
        Assert.Equal(140, outcome.Usage.CompletionTokens);
    }

    /// <summary>
    /// Every recorded call names the model that answered it rather than the one its step is configured for. A fallback
    /// chain lets the endpoint route past the primary, so reading the model off config would file the turn's whole
    /// trail under a model that never ran.
    /// </summary>
    [Fact]
    public async Task Recorded_calls_name_the_model_that_answered()
    {
        // A clean turn, where the caller reports a model other than the configured one as having answered.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.");
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Run the turn.
        var outcome = await RunAsync(caller);

        // Every call the turn recorded, across the generate step and each guard.
        var calls = outcome.Attempts.SelectMany(attempt => attempt.Calls).ToList();

        // Each one names the model that answered, which is not the one its step routes to.
        Assert.NotEmpty(calls);
        Assert.All(calls, call => Assert.Equal(ServedModel, call.Model));
    }

    /// <summary>
    /// The loop refuses a transcript whose last turn isn't the candidate's — there's nothing to reply to.
    /// </summary>
    [Fact]
    public async Task Loop_refuses_a_transcript_not_awaiting_the_examiner()
    {
        // A strict caller — the loop must reject the transcript before any model call.
        var caller = new Mock<ILlmChatCaller>(MockBehavior.Strict);

        // A transcript that ends on an examiner turn.
        var transcript = Transcript.Parse("## Candidate\n\ndefense\n\n## Examiner\n\nquestion");

        // Under throwaway settings, run the loop against it.
        await WithTempSettingsAsync(async settings =>
        {
            // Build the examiner over the strict caller.
            var examiner = new ExaminerEngine(caller.Object, MsOptions.Create(settings));

            // It throws instead of calling the model.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => examiner.NextReplyAsync(
                    new ExaminerInput("problem", "reference", transcript), new ModelUsageAccumulator()));

            // The bool is ignored — the assertion is the point.
            return true;
        });
    }

    /// <summary>
    /// A reply already written is judged the way a drafted one is, and nothing is drafted: the math-check reads it,
    /// with its math in dollars, as the proposed answer to the whole conversation, the language check reads it beside
    /// the candidate's latest turn alone, and the attempt records only the guards' calls.
    /// </summary>
    [Fact]
    public async Task A_checked_reply_is_judged_like_a_draft_without_drafting_one()
    {
        // A strict caller, so a generate call fails the test outright.
        var caller = new Mock<ILlmChatCaller>(MockBehavior.Strict);

        // Every guard clears the reply, the math-check and the language check keeping what they were asked to read.
        var mathRequests = new List<ChatCallRequest>();
        caller.Setup(mock => mock.CompleteAsync<MathCheckResult>(
                Capture.In(mathRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanMath()));
        SetupStep(caller, CleanLeak());
        var languageRequests = new List<ChatCallRequest>();
        caller.Setup(mock => mock.CompleteAsync<LanguageCheckResult>(
                Capture.In(languageRequests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLanguage()));
        SetupStep(caller, CleanRoute());

        // A conversation holding an earlier exchange before the candidate's latest turn, which the reply answers.
        var transcript = Transcript.Parse(
            "## Candidate\n\nmy defense\n\n## Examiner\n\nan earlier question\n\n## Candidate\n\nmy answer");

        // Check a reply whose math is bracket-delimited.
        var attempt = await WithTempSettingsAsync(settings =>
            new ExaminerEngine(caller.Object, MsOptions.Create(settings)).CheckReplyAsync(
                new ExaminerInput("problem", "reference", transcript), @"Why is \(p^2+1\) odd?",
                new ModelUsageAccumulator()));

        // The reply comes back in dollars.
        Assert.Equal("Why is $p^2+1$ odd?", attempt.Reply);

        // The math-check's user message, one text.
        var mathText = Assert.IsType<ChatText>(Assert.Single(mathRequests[0].UserMessage.Parts)).Text;

        // The math-check read the reply in dollars, after the whole conversation.
        Assert.Contains("an earlier question", mathText);
        Assert.EndsWith("Why is $p^2+1$ odd?", mathText);

        // The language check's user message, one text.
        var languageText = Assert.IsType<ChatText>(Assert.Single(languageRequests[0].UserMessage.Parts)).Text;

        // The language check read the reply beside the candidate's latest turn, and nothing before that turn.
        Assert.Contains("my answer", languageText);
        Assert.DoesNotContain("an earlier question", languageText);

        // Every guard's step, in the order the guards start.
        ExaminerStep[] steps =
            [ExaminerStep.MathCheck, ExaminerStep.LeakCheck, ExaminerStep.LanguageCheck, ExaminerStep.RouteCheck];

        // The attempt records a call for each guard and no generate call.
        Assert.Equal(steps, attempt.Calls.Select(call => call.Step));
    }

    /// <summary>
    /// A conversation without drawings reaches every step as one text, pinned byte for byte. The expected texts are
    /// written out rather than rendered from the transcript, so a change to the rendering can't move both sides of the
    /// comparison.
    /// </summary>
    [Fact]
    public async Task A_conversation_without_drawings_reaches_every_step_as_its_text()
    {
        // A conversation with an earlier exchange before the candidate's latest turn.
        var transcript = Transcript.Parse(
            "## Candidate\n\nmy defense\n\n## Examiner\n\nan earlier question\n\n## Candidate\n\nmy answer");

        // Run a turn, keeping each step's user message.
        var messages = await RunCapturingUserMessagesAsync(transcript, DraftTurnAsync);

        // The whole conversation, the text generate replies to.
        const string conversation =
            "## Candidate\n\nmy defense\n\n## Examiner\n\nan earlier question\n\n## Candidate\n\nmy answer";

        // Generate reads the conversation as one text.
        Assert.Equal<ChatPart>([new ChatText(conversation)], messages[nameof(ExaminerStep.Generate)]);

        // The same conversation with the proposed reply under its heading, the text a reference guard judges.
        const string judged = conversation + "\n\n## Examiner (proposed)\n\na reply.";

        // Every reference guard reads the conversation and the reply as one text.
        Assert.Equal<ChatPart>([new ChatText(judged)], messages[nameof(ExaminerStep.MathCheck)]);
        Assert.Equal<ChatPart>([new ChatText(judged)], messages[nameof(ExaminerStep.LeakCheck)]);
        Assert.Equal<ChatPart>([new ChatText(judged)], messages[nameof(ExaminerStep.RouteCheck)]);

        // The language check reads the candidate's latest turn and the reply, as one text.
        Assert.Equal<ChatPart>(
            [new ChatText("## Candidate\n\nmy answer\n\n## Examiner (proposed)\n\na reply.")],
            messages[nameof(ExaminerStep.LanguageCheck)]);
    }

    /// <summary>
    /// A drawing the candidate sent reaches generate and every reference guard right after the text it came with, and
    /// a guard reads the proposed reply after it. The language check reads text alone: it compares two pieces of
    /// prose, and a drawing holds none.
    /// </summary>
    [Fact]
    public async Task A_drawing_reaches_every_step_but_the_language_check()
    {
        // A few bytes standing in for a drawing.
        byte[] drawing = [0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02];

        // A candidate turn sent with that drawing.
        var transcript = new Transcript(
            [new TranscriptTurn(TranscriptRole.Candidate, "see my drawing", [drawing])]);

        // Run a turn, keeping each step's user message.
        var messages = await RunCapturingUserMessagesAsync(transcript, DraftTurnAsync);

        // The candidate's text through the drawing's caption, then the drawing.
        ChatPart[] conversation =
        [
            new ChatText("## Candidate\n\nsee my drawing\n\nTheir drawing 1:"),
            new ChatImage(drawing, MediaTypeNames.Image.Jpeg),
        ];

        // Generate reads exactly those parts.
        Assert.Equal(conversation, messages[nameof(ExaminerStep.Generate)]);

        // The same parts with the proposed reply after the drawing.
        ChatPart[] judged = [.. conversation, new ChatText("\n\n## Examiner (proposed)\n\na reply.")];

        // Every reference guard reads exactly those parts.
        Assert.Equal(judged, messages[nameof(ExaminerStep.MathCheck)]);
        Assert.Equal(judged, messages[nameof(ExaminerStep.LeakCheck)]);
        Assert.Equal(judged, messages[nameof(ExaminerStep.RouteCheck)]);

        // The language check reads the candidate's text and the reply, without the drawing.
        Assert.Equal<ChatPart>(
            [new ChatText("## Candidate\n\nsee my drawing\n\n## Examiner (proposed)\n\na reply.")],
            messages[nameof(ExaminerStep.LanguageCheck)]);
    }

    /// <summary>
    /// A reply already written is judged with the candidate's drawing in place too: a reference guard reads the
    /// drawing between the candidate's text and the reply.
    /// </summary>
    [Fact]
    public async Task A_checked_reply_is_judged_with_the_drawing()
    {
        // A few bytes standing in for a drawing.
        byte[] drawing = [0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02];

        // A candidate turn sent with that drawing.
        var transcript = new Transcript(
            [new TranscriptTurn(TranscriptRole.Candidate, "see my drawing", [drawing])]);

        // Check a written reply, keeping each check's user message.
        var messages = await RunCapturingUserMessagesAsync(transcript,
            (examiner, input) => examiner.CheckReplyAsync(input, "a reply.", new ModelUsageAccumulator()));

        // The candidate's text through the drawing's caption, the drawing, then the reply under judgement.
        ChatPart[] judged =
        [
            new ChatText("## Candidate\n\nsee my drawing\n\nTheir drawing 1:"),
            new ChatImage(drawing, MediaTypeNames.Image.Jpeg),
            new ChatText("\n\n## Examiner (proposed)\n\na reply."),
        ];

        // The math check reads exactly those parts.
        Assert.Equal(judged, messages[nameof(ExaminerStep.MathCheck)]);
    }

    /// <summary>
    /// Runs the examiner over a conversation with every check clearing the reply, and hands back the user message each
    /// step was sent.
    /// </summary>
    /// <param name="transcript">The conversation the reply answers.</param>
    /// <param name="run">The examiner call to make: drafting a turn, or checking a written reply.</param>
    /// <returns>Each step's user message parts, keyed by the step's name.</returns>
    private static async Task<IReadOnlyDictionary<string, IReadOnlyList<ChatPart>>> RunCapturingUserMessagesAsync(
        Transcript transcript, Func<IExaminer, ExaminerInput, Task> run)
    {
        // A reply every check clears, so each step is called once.
        var caller = new Mock<ILlmChatCaller>();
        SetupTextStep(caller, "a reply.");
        SetupStep(caller, CleanMath());
        SetupStep(caller, CleanLeak());
        SetupStep(caller, CleanLanguage());
        SetupStep(caller, CleanRoute());

        // Make the call under throwaway prompt templates.
        await WithTempSettingsAsync(async settings =>
        {
            // Run the call over the conversation.
            await run(
                new ExaminerEngine(caller.Object, MsOptions.Create(settings)),
                new ExaminerInput("problem", "reference", transcript));

            // The bool is ignored; the requests are the point.
            return true;
        });

        // Every request the call sent, each step's user message under its name.
        return caller.Invocations
            .Select(invocation => (ChatCallRequest)invocation.Arguments[0])
            .ToDictionary(request => request.StepName, request => request.UserMessage.Parts);
    }

    /// <summary>
    /// Drafts the examiner's next turn: a reply, then every check over it.
    /// </summary>
    /// <param name="examiner">The examiner to draft with.</param>
    /// <param name="input">The problem, its reference and the conversation.</param>
    /// <returns>A task that completes once the turn is drafted and checked.</returns>
    private static Task DraftTurnAsync(IExaminer examiner, ExaminerInput input) =>
        examiner.NextReplyAsync(input, new ModelUsageAccumulator());

    /// <summary>
    /// Runs one turn of the loop against the fake caller over a minimal conversation awaiting the examiner, wiring the
    /// loop to throwaway prompt templates.
    /// </summary>
    /// <param name="caller">The fake chat caller with its steps set up.</param>
    /// <param name="reference">The reference solution the turn runs against.</param>
    /// <param name="turnSoFarNote">Text to write into a stand-in for the shipped turn-so-far note; null leaves it the
    /// shipped one.</param>
    /// <returns>The turn's outcome.</returns>
    private static async Task<ExaminerTurnOutcome> RunAsync(
        Mock<ILlmChatCaller> caller, string reference = "reference", string? turnSoFarNote = null)
    {
        // A minimal transcript ending on a candidate turn.
        var transcript = Transcript.Parse("## Candidate\n\nmy defense");

        // Run the loop under throwaway prompt templates and hand back its outcome.
        return await WithTempSettingsAsync(settings =>
            new ExaminerEngine(caller.Object, MsOptions.Create(settings))
                .NextReplyAsync(new ExaminerInput("problem", reference, transcript), new ModelUsageAccumulator()),
            turnSoFarNote: turnSoFarNote);
    }

    /// <summary>
    /// Runs a turn whose first three drafts are each sent back for different flaws, so the revision cap runs out and the
    /// holding fallback is written as a fourth generation. The marked note stands in for the shipped turn-so-far note.
    /// </summary>
    /// <returns>The turn's outcome and the request behind each generation, in order.</returns>
    private static async Task<(ExaminerTurnOutcome Outcome, List<ChatCallRequest> Requests)> RunFlaggedTurnAsync()
    {
        // Capture each generate call's request as it lands.
        var requests = new List<ChatCallRequest>();
        var caller = new Mock<ILlmChatCaller>();
        caller.SetupSequence(mock => mock.CompleteTextAsync(
                Capture.In(requests), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result("first draft"))
            .ReturnsAsync(Result("second draft"))
            .ReturnsAsync(Result("third draft"))
            .ReturnsAsync(Result("holding reply"));

        // The first draft has a wrong claim and a guessed gender, the next two leak and take over, and the fallback is
        // clean.
        caller.SetupSequence(mock => mock.CompleteAsync<MathCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanMath() with { Holds = false, Correction = "the bound is at most 1/2" }))
            .ReturnsAsync(Result(CleanMath()))
            .ReturnsAsync(Result(CleanMath()))
            .ReturnsAsync(Result(CleanMath()));
        caller.SetupSequence(mock => mock.CompleteAsync<LeakCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLeak()))
            .ReturnsAsync(Result(CleanLeak() with { Leaks = true, WhatLeaked = "the pairing" }))
            .ReturnsAsync(Result(CleanLeak() with { Leaks = true, WhatLeaked = "the pairing again" }))
            .ReturnsAsync(Result(CleanLeak()));
        caller.SetupSequence(mock => mock.CompleteAsync<LanguageCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanLanguage() with { GendersTheReader = true }))
            .ReturnsAsync(Result(CleanLanguage()))
            .ReturnsAsync(Result(CleanLanguage()))
            .ReturnsAsync(Result(CleanLanguage()));
        caller.SetupSequence(mock => mock.CompleteAsync<RouteCheckResult>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(CleanRoute()))
            .ReturnsAsync(Result(CleanRoute() with { TakesOver = true }))
            .ReturnsAsync(Result(CleanRoute() with { TakesOver = true }))
            .ReturnsAsync(Result(CleanRoute()));

        // Run the turn and hand back the outcome beside the requests.
        return (await RunAsync(caller, turnSoFarNote: MarkedTurnSoFar()), requests);
    }

    /// <summary>
    /// Runs a turn with a stand-in for a shipped note, and asserts that reading that note drew the given refusal.
    /// The caller is strict: the notes are read before the first model call, so a refused note never reaches it.
    /// </summary>
    /// <typeparam name="TRefusal">The refusal the stand-in note has to draw.</typeparam>
    /// <param name="leakNote">The stand-in leak note's text; null leaves it the shipped one.</param>
    /// <param name="turnSoFarNote">The stand-in turn-so-far note's text; null leaves it the shipped one.</param>
    /// <returns>A task that completes once the refusal was drawn.</returns>
    private static async Task RefusedNoteAsync<TRefusal>(string? leakNote = null, string? turnSoFarNote = null)
        where TRefusal : ExaminerNoteException
    {
        // A caller nothing should call.
        var caller = new Mock<ILlmChatCaller>(MockBehavior.Strict);

        // Run the turn under the stand-in, which has to draw the given refusal and no other.
        await Assert.ThrowsAsync<TRefusal>(
            () => WithTempSettingsAsync(
                settings => new ExaminerEngine(caller.Object, MsOptions.Create(settings))
                    .NextReplyAsync(
                        new ExaminerInput("problem", "reference", Transcript.Parse("## Candidate\n\nmy defense")),
                        new ModelUsageAccumulator()),
                leakNote, turnSoFarNote));
    }

    /// <summary>
    /// Writes throwaway prompt templates to a temp folder, builds settings pointing at them, runs the body, and cleans
    /// up — the loop reads each step's prompt file before calling the model, so the files must exist. The notes are
    /// the shipped ones by default, since the tests read the wording the engine actually runs under.
    /// </summary>
    /// <typeparam name="T">The body's result type.</typeparam>
    /// <param name="body">The work to run against the built settings.</param>
    /// <param name="leakNote">Text to write into a stand-in for the shipped leak note, for a test exercising how a
    /// malformed note is read; null leaves it the shipped one.</param>
    /// <param name="turnSoFarNote">Text to write into a stand-in for the shipped turn-so-far note; null leaves it the
    /// shipped one.</param>
    /// <returns>The body's result.</returns>
    private static async Task<T> WithTempSettingsAsync<T>(
        Func<ExaminerSettings, Task<T>> body, string? leakNote = null, string? turnSoFarNote = null)
    {
        // A temp folder to hold the throwaway prompt files.
        var directory = Directory.CreateTempSubdirectory("examiner-loop-tests");

        // Build settings over those prompts, cleaning the folder up after.
        try
        {
            // Write one placeholder prompt per step and point a step's settings at it.
            ChatStepSettings Step(string name)
            {
                var path = Path.Combine(directory.FullName, name);
                File.WriteAllText(path, "{problem} {reference} {hints_note} {revision_note}");
                return new ChatStepSettings { Prompt = path, Model = ConfiguredModel };
            }

            // Settings wired to the throwaway prompts and the real notes.
            var settings = new ExaminerSettings
            {
                Generate = Step("generate.txt"),
                MathCheck = Step("math-check.txt"),
                LeakCheck = Step("leak-check.txt"),
                LanguageCheck = Step("language-check.txt"),
                RouteCheck = Step("route-check.txt"),
                Notes = ExaminerNotesFixture.Shipped(),
                MaxRevisions = RevisionCap,
            };

            // Writes a stand-in note beside the throwaway prompts, so it's cleaned up with them.
            string StandIn(string name, string text)
            {
                // The stand-in's path.
                var notePath = Path.Combine(directory.FullName, name);

                // Write the supplied text into it.
                File.WriteAllText(notePath, text);

                // Hand back where it lives.
                return notePath;
            }

            // Point the leak note at a stand-in when the test supplied one.
            if (leakNote is not null)
                settings.Notes.Leak = StandIn("leak-note.txt", leakNote);

            // Point the turn-so-far note at a stand-in when the test supplied one.
            if (turnSoFarNote is not null)
                settings.Notes.TurnSoFar = StandIn("turn-so-far-note.txt", turnSoFarNote);

            // Run the body against them.
            return await body(settings);
        }
        finally
        {
            // Drop the temp prompt files.
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// A stand-in for the shipped turn-so-far note, built from it: the same sections, each reduced to its own name
    /// followed by the placeholders the shipped one carries, on one line. A test can then pin what a retry shows without
    /// pinning the wording or the layout the note ships with.
    /// </summary>
    /// <returns>The stand-in's text.</returns>
    private static string MarkedTurnSoFar()
    {
        // The note as shipped.
        var shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", "Notes", "turn-so-far.txt"));

        // Each section runs from its header to the next one, or to the end of the file.
        var sectionPattern = new Regex(
            @"^\[([a-z-]+)\]\r?\n(.*?)(?=^\[|\z)", RegexOptions.Multiline | RegexOptions.Singleline);

        // Each section reduced to its name and its placeholders.
        return sectionPattern.Replace(shipped, section =>
        {
            // The name the engine reads the section under.
            var name = section.Groups[1].Value;

            // The placeholders the shipped wording carries, in the order it carries them.
            var placeholders = Regex.Matches(section.Groups[2].Value, @"\{\w+\}")
                .Select(placeholder => placeholder.Value)
                .Distinct();

            // The section, with a blank line before the next one.
            return $"[{name}]\n{name}{string.Concat(placeholders.Select(placeholder => $" {placeholder}"))}\n\n";
        });
    }

    /// <summary>
    /// A math-check verdict with nothing flagged: every claim holds, and the reply asks on about a solution that isn't
    /// complete yet. Each test bends it into the one fault it exercises.
    /// </summary>
    /// <returns>The clean verdict.</returns>
    private static MathCheckResult CleanMath() =>
        new(Holds: true, Correction: "", Closes: false, Complete: false, Owed: "why the pairing covers every block");

    /// <summary>
    /// A leak-check verdict with nothing flagged, which each test bends into the one fault it exercises.
    /// </summary>
    /// <returns>The clean verdict.</returns>
    private static LeakCheckResult CleanLeak() =>
        new(Leaks: false, WhatLeaked: "");

    /// <summary>
    /// A language-check verdict on a reply that stayed in the candidate's language.
    /// </summary>
    /// <returns>The clean verdict.</returns>
    private static LanguageCheckResult CleanLanguage() =>
        new(SwitchesLanguage: false, CandidateLanguage: "English", GendersTheReader: false);

    /// <summary>
    /// A route-check verdict that finds the reply on the candidate's own route.
    /// </summary>
    /// <returns>The clean verdict.</returns>
    private static RouteCheckResult CleanRoute() =>
        new(Work: "listed every case and counted", Taken: "every case", Restates: "", TakesOver: false);

    /// <summary>
    /// Wraps a value in a chat-call result carrying the given cost and tokens, the shape a caller hands back.
    /// </summary>
    /// <typeparam name="TResponse">The shape the reply is read into.</typeparam>
    /// <param name="value">The reply.</param>
    /// <param name="cost">The cost the call reports.</param>
    /// <param name="promptTokens">The prompt tokens the call reports.</param>
    /// <param name="completionTokens">The completion tokens the call reports.</param>
    /// <returns>The wrapped result.</returns>
    private static ChatCallResult<TResponse> Result<TResponse>(
        TResponse value, decimal cost = 0m, int promptTokens = 0, int completionTokens = 0) =>
        new(value, ServedModel,
            new ModelUsage(cost, promptTokens, completionTokens, ReasoningTokens: 0, CachedPromptTokens: 0));

    /// <summary>
    /// Sets the fake caller to answer any call binding to <typeparamref name="TResponse"/> with the given response,
    /// carrying the given cost and tokens.
    /// </summary>
    /// <typeparam name="TResponse">The response type the step binds into.</typeparam>
    /// <param name="caller">The fake caller to configure.</param>
    /// <param name="response">The response it should return.</param>
    /// <param name="cost">The cost the call reports.</param>
    /// <param name="promptTokens">The prompt tokens the call reports.</param>
    /// <param name="completionTokens">The completion tokens the call reports.</param>
    private static void SetupStep<TResponse>(
        Mock<ILlmChatCaller> caller, TResponse response,
        decimal cost = 0m, int promptTokens = 0, int completionTokens = 0) =>
        caller.Setup(mock => mock.CompleteAsync<TResponse>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(response, cost, promptTokens, completionTokens));

    /// <summary>
    /// Asserts how many times the fake caller was asked for a completion binding to <typeparamref name="TResponse"/>.
    /// </summary>
    /// <typeparam name="TResponse">The response type the step binds into.</typeparam>
    /// <param name="caller">The fake caller to check.</param>
    /// <param name="times">The expected number of calls.</param>
    private static void VerifyStepCalled<TResponse>(Mock<ILlmChatCaller> caller, Times times) =>
        caller.Verify(mock => mock.CompleteAsync<TResponse>(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()), times);

    /// <summary>
    /// Sets the fake caller to answer any plain-text call — the generate step — with the given reply, carrying the
    /// given cost and tokens.
    /// </summary>
    /// <param name="caller">The fake caller to configure.</param>
    /// <param name="reply">The reply text it should return.</param>
    /// <param name="cost">The cost the call reports.</param>
    /// <param name="promptTokens">The prompt tokens the call reports.</param>
    /// <param name="completionTokens">The completion tokens the call reports.</param>
    private static void SetupTextStep(
        Mock<ILlmChatCaller> caller, string reply,
        decimal cost = 0m, int promptTokens = 0, int completionTokens = 0) =>
        caller.Setup(mock => mock.CompleteTextAsync(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result(reply, cost, promptTokens, completionTokens));

    /// <summary>
    /// Asserts how many times the fake caller was asked for a plain-text completion — the generate step.
    /// </summary>
    /// <param name="caller">The fake caller to check.</param>
    /// <param name="times">The expected number of calls.</param>
    private static void VerifyTextStepCalled(Mock<ILlmChatCaller> caller, Times times) =>
        caller.Verify(mock => mock.CompleteTextAsync(
                It.IsAny<ChatCallRequest>(), It.IsAny<CancellationToken>()), times);
}
