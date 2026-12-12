namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// What asking the examiner for a hint does for the student in a conversation right now.
/// </summary>
public enum DefenseHint
{
    /// <summary>
    /// There is no hint to ask: the examiner's last reply ended the conversation, so she has no more questions.
    /// </summary>
    Unavailable = 0,

    /// <summary>
    /// A hint can be asked, and what the student sends counts for nothing in their grade.
    /// </summary>
    Free = 1,

    /// <summary>
    /// A hint can be asked, and it costs points: the student's graded entry is still counting what they send.
    /// </summary>
    CostsPoints = 2,
}
