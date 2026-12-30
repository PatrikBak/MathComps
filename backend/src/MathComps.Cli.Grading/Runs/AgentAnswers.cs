using MathComps.Infrastructure.Services.PreGradings;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// What the writer of a problem's marking scheme answers.
/// </summary>
/// <param name="Scheme">The scheme's text.</param>
/// <param name="Calls">The judgment calls in it that a person may see differently.</param>
internal sealed record SchemeAnswer(string Scheme, IReadOnlyList<string> Calls);

/// <summary>
/// What a grader of one solution answers.
/// </summary>
/// <param name="Proposal">The suggested mark with what it is made of.</param>
/// <param name="Request">What the grader asks of the scheme; null when nothing.</param>
internal sealed record GradeAnswer(AgentProposal Proposal, SchemeRequest? Request);

/// <summary>
/// The part of a proposal its grader writes.
/// </summary>
/// <param name="Summary"><inheritdoc cref="GradeProposalResult" path="/param[@name='Summary']"/></param>
/// <param name="TheirWork"><inheritdoc cref="GradeProposalResult" path="/param[@name='TheirWork']"/></param>
/// <param name="Help"><inheritdoc cref="GradeProposalResult" path="/param[@name='Help']"/></param>
/// <param name="Missing"><inheritdoc cref="GradeProposalResult" path="/param[@name='Missing']"/></param>
/// <param name="NeedsDecision"><inheritdoc cref="GradeProposalResult" path="/param[@name='NeedsDecision']"/></param>
internal sealed record AgentProposal(
    string Summary,
    IReadOnlyList<GradePointResult> TheirWork,
    IReadOnlyList<GradePointResult> Help,
    IReadOnlyList<GradeMissingResult> Missing,
    string? NeedsDecision);

/// <summary>
/// What a grader asks of the scheme: to correct a line which gives an unfair mark, or to add one which is missing.
/// </summary>
/// <param name="Kind">Whether the request corrects a line or adds one.</param>
/// <param name="Why">What is wrong with the scheme as it stands.</param>
/// <param name="SchemeMark">What the scheme gives the solution, where a line of it is wrong.</param>
internal sealed record SchemeRequest(string Kind, string Why, int? SchemeMark = null);

/// <summary>
/// What the keeper of a scheme, the agent which rules on changes to it, answers to the graders' requests.
/// </summary>
/// <param name="Answers">The answer to each request, by the code of the asking grader's solution.</param>
/// <param name="Scheme">The changed scheme; null when nothing changed.</param>
internal sealed record KeeperAnswer(IReadOnlyDictionary<string, string> Answers, string? Scheme);

/// <summary>
/// What the reader of a student's whole round answers.
/// </summary>
/// <param name="Ideas">What to tell the student about each marked problem, by its slug.</param>
/// <param name="Round">One idea about the whole round; null when there is none.</param>
internal sealed record FeedbackAnswer(IReadOnlyDictionary<string, IReadOnlyList<string>> Ideas, RoundIdea? Round);

/// <summary>
/// An idea about the whole round, told under one of its problems.
/// </summary>
/// <param name="Problem">The problem's slug.</param>
/// <param name="Text">The idea.</param>
internal sealed record RoundIdea(string Problem, string Text);

/// <summary>
/// What a reader of the examiner's replies answers.
/// </summary>
/// <param name="Remarks">The replies a grader would stop at.</param>
internal sealed record ExaminerAnswer(IReadOnlyList<ExaminerRemark> Remarks);

/// <summary>
/// One reply of the examiner that could have been better.
/// </summary>
/// <param name="Solution">The code of the solution the reply is in.</param>
/// <param name="Message">The reply.</param>
/// <param name="Category"><inheritdoc cref="GradeRemarkResult" path="/param[@name='Category']"/></param>
/// <param name="Text"><inheritdoc cref="GradeRemarkResult" path="/param[@name='Text']"/></param>
internal sealed record ExaminerRemark(string Solution, MessageReference Message, string Category, string Text);
