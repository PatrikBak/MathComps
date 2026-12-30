using MathComps.Shared.Extensions;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// One reason the results of a problem are not uploaded.
/// </summary>
/// <remarks>
/// A place names the value at fault. Inside a proposal it starts with the student, or the entry where they have no
/// username, and goes on with the path to the value.
/// </remarks>
public abstract record UploadRefusal
{
    /// <summary>
    /// The refusal as one line.
    /// </summary>
    public abstract string Description { get; }
}

/// <summary>
/// The group has no problem of the results' slug.
/// </summary>
public sealed record ProblemNotInGroup : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => "The group has no such problem.";
}

/// <summary>
/// The problem has a run which finished at this very instant.
/// </summary>
/// <param name="FinishedAt"><inheritdoc cref="Domain.EfCoreEntities.PreGrading.FinishedAt" path="/summary"/></param>
public sealed record AlreadyUploaded(DateTimeOffset FinishedAt) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description =>
        $"A run that finished at this very instant, {FinishedAt.ToUtcMinute()}, is uploaded already.";
}

/// <summary>
/// The commit is named by something else than its full hash.
/// </summary>
/// <param name="GitCommit">What names it.</param>
public sealed record CommitNotFullHash(string GitCommit) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"gitCommit '{GitCommit}' is not a full hash of 40 hex digits.";
}

/// <summary>
/// The problem has no finished solution under the entry.
/// </summary>
/// <param name="EntryId">The entry.</param>
public sealed record NoSuchSolution(Guid EntryId) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"Entry {EntryId} holds no finished solution of the problem.";
}

/// <summary>
/// A solution has a second proposal.
/// </summary>
/// <param name="Place">The solution.</param>
public sealed record RepeatedSolution(string Place) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: a second proposal for the same solution.";
}

/// <summary>
/// A text that has to say something is blank.
/// </summary>
/// <param name="Place">The text.</param>
public sealed record BlankText(string Place) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: blank. Nothing to say is null, where the value may be left out.";
}

/// <summary>
/// The site cannot draw a text.
/// </summary>
/// <param name="Place">The text.</param>
/// <param name="Reason">Why it doesn't render.</param>
public sealed record TextWontRender(string Place, string Reason) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: won't render. {Reason}";
}

/// <summary>
/// The points of a solution add up past the full mark.
/// </summary>
/// <param name="Place">The solution.</param>
/// <param name="Mark">What they add up to.</param>
public sealed record PastTopMark(string Place, int Mark) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: the points add up to {Mark}, past the full mark.";
}

/// <summary>
/// A line that scores is worth nothing or less.
/// </summary>
/// <param name="Place">The line.</param>
/// <param name="Points">What it is worth.</param>
public sealed record PointsBelowOne(string Place, int Points) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: worth {Points}, and a line that scores is worth at least 1.";
}

/// <summary>
/// A line names no message.
/// </summary>
/// <param name="Place">The line.</param>
public sealed record NoMessage(string Place) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: names no message.";
}

/// <summary>
/// A named message is none of the solution's.
/// </summary>
/// <param name="Place">What names it.</param>
/// <param name="Message">The message named.</param>
public sealed record NoSuchMessage(string Place, MessageReference Message) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description =>
        $"{Place}: conversation {Message.Conversation} has no message {Message.Message} that counts.";
}

/// <summary>
/// A remark sits on a message the examiner did not write.
/// </summary>
/// <param name="Place">The remark.</param>
/// <param name="Message">The message it sits on.</param>
public sealed record RemarkOffReply(string Place, MessageReference Message) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description =>
        $"{Place}: message {Message.Message} of conversation {Message.Conversation} is not one of Mathilda's replies.";
}

/// <summary>
/// A remark names no known category.
/// </summary>
/// <param name="Place">The remark.</param>
/// <param name="Category">What it names.</param>
public sealed record UnknownCategory(string Place, string Category) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: unknown category '{Category}'.";
}

/// <summary>
/// A remark is filed as praise.
/// </summary>
/// <param name="Place">The remark.</param>
public sealed record PraiseRemark(string Place) : UploadRefusal
{
    /// <inheritdoc/>
    public override string Description => $"{Place}: a remark is never praise.";
}
