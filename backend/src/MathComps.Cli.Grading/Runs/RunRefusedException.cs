using MathComps.Shared.Extensions;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// A reason a command of a run can't go on, worded for whoever ran it.
/// </summary>
/// <param name="message">The reason.</param>
public abstract class RunRefusedException(string message) : Exception(message);

/// <summary>
/// The run's folder holds no solution to work on.
/// </summary>
/// <param name="folder">The folder of the exported problems.</param>
public sealed class NoSolutionsException(string folder) : RunRefusedException($"No solutions in {folder}.");

/// <summary>
/// A file among the exported problems doesn't read as one.
/// </summary>
/// <param name="path">The file.</param>
/// <param name="reason">What is wrong with it, and where.</param>
public sealed class UnreadableProblemException(string path, string reason) : RunRefusedException($"{path}: {reason}");

/// <summary>
/// Two students' solutions would go by one short name.
/// </summary>
/// <param name="codes">The short names more than one entry goes by.</param>
public sealed class CodeClashException(IReadOnlyList<string> codes)
    : RunRefusedException($"Two entry ids end in {codes.ToJoinedString()}, so their names clash.");

/// <summary>
/// A problem was named which has no solutions in the run's folder.
/// </summary>
/// <param name="slugs">The slugs with no solutions.</param>
/// <param name="folder">The folder of the exported problems.</param>
public sealed class UnknownProblemException(IReadOnlyList<string> slugs, string folder)
    : RunRefusedException($"No solutions of {slugs.ToJoinedString()} in {folder}.");

/// <summary>
/// A file the run needs isn't there.
/// </summary>
/// <param name="path">The file.</param>
public sealed class MissingRunFileException(string path) : RunRefusedException($"{path} is missing.");

/// <summary>
/// The files which decide how a run works differ from the commit.
/// </summary>
/// <param name="changes">The changed files, each as a line of git's status.</param>
public sealed class UncommittedRunCodeException(IReadOnlyList<string> changes)
    : RunRefusedException(
        $"These files aren't committed, so no commit describes this run:\n{changes.ToJoinedString("\n")}");

/// <summary>
/// The workflow's run broke before it returned anything.
/// </summary>
/// <param name="reason">What stopped it.</param>
public sealed class RunWithoutResultException(string reason)
    : RunRefusedException($"The run ended with no result: {reason}");

/// <summary>
/// Some agents of the run never answered.
/// </summary>
/// <param name="labels">The labels of the agents which never answered.</param>
public sealed class UnansweredAgentsException(IReadOnlyList<string?> labels)
    : RunRefusedException($"These agents never answered: {labels.ToJoinedString()}. Resume the run, then collect it.");

/// <summary>
/// The journal lacks an answer the run's summary names.
/// </summary>
/// <param name="label">The agent's label.</param>
public sealed class MissingAnswerException(string label)
    : RunRefusedException($"The journal holds no answer of {label}.");

/// <summary>
/// A piece of what the run left has another shape than the tool reads.
/// </summary>
/// <param name="source">What the piece is.</param>
/// <param name="reason">What is wrong with it, and where.</param>
public sealed class AnswerShapeException(string source, string reason) : RunRefusedException($"{source}: {reason}");

/// <summary>
/// The run names both a scheme it started with and a writer of one, or neither.
/// </summary>
/// <param name="slug">The problem.</param>
public sealed class SchemeWriterMismatchException(string slug)
    : RunRefusedException($"{slug}: the run names a scheme and a writer of one, or neither.");

/// <summary>
/// The run marked a solution the problem file doesn't hold.
/// </summary>
/// <param name="slug">The problem.</param>
/// <param name="codes">The solutions' codes.</param>
public sealed class UnknownSolutionCodeException(string slug, IReadOnlyList<string> codes)
    : RunRefusedException($"{slug}: no solution {codes.ToJoinedString()} in the problem file.");

/// <summary>
/// A solution with no suggestion yet got none from the run.
/// </summary>
/// <param name="slug">The problem.</param>
/// <param name="codes">The solutions' codes.</param>
public sealed class UnmarkedSolutionException(string slug, IReadOnlyList<string> codes)
    : RunRefusedException(
        $"{slug}: nobody marked {codes.ToJoinedString()}. Did its file change after the run started?");

/// <summary>
/// The run marked a solution and named nobody for its feedback.
/// </summary>
/// <param name="slug">The problem.</param>
/// <param name="code">The solution.</param>
public sealed class MissingFeedbackException(string slug, string code)
    : RunRefusedException($"{slug}: no feedback for {code}.");

/// <summary>
/// A reader of a student's round said nothing about a problem it was to give ideas for.
/// </summary>
/// <param name="slug">The problem.</param>
/// <param name="label">The reader's label.</param>
public sealed class MissingIdeasException(string slug, string label)
    : RunRefusedException($"{slug}: the answer of {label} has no ideas for it.");

/// <summary>
/// An idea about the whole round sits under a problem the run didn't mark for the student, where it would be lost.
/// </summary>
/// <param name="labels">The labels of the agents whose idea about the round would be lost.</param>
public sealed class UnplacedRoundIdeaException(IReadOnlyList<string> labels)
    : RunRefusedException(
        $"The round idea of {labels.ToJoinedString()} is on a problem the run didn't mark for that student.");

/// <summary>
/// Other results lie where the run's would go.
/// </summary>
/// <param name="paths">The results files holding other results.</param>
public sealed class ResultsDifferException(IReadOnlyList<string> paths)
    : RunRefusedException(
        $"There are other results in {paths.ToJoinedString()} already. Move them away to take these.");

/// <summary>
/// There are no results to check.
/// </summary>
/// <param name="folder">The folder of the results.</param>
public sealed class NoResultsException(string folder) : RunRefusedException($"No results in {folder}.");

/// <summary>
/// No transcript of a run shows a tool call, so there is nothing to audit.
/// </summary>
/// <param name="folder">The folder of the transcripts.</param>
public sealed class NoToolCallsException(string folder)
    : RunRefusedException($"No agent's transcript in {folder} shows a tool call, so there is nothing to audit.");
