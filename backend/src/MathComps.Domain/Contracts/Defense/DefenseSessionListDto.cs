namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// A problem's defense conversations, and the caps a further one is held to. The caps travel with every read,
/// since they are configuration the server can be given a new value for at any time.
/// </summary>
/// <param name="Sessions">The conversations, most recently active first.</param>
/// <param name="Limits"><inheritdoc cref="DefenseLimitsDto" path="/summary"/></param>
/// <param name="NewConversationHintCostsPoints">
/// Whether a hint the student asks for in a conversation yet to be started costs them points: they are graded on the
/// problem, and their entry still counts what they send. A first hint can always be asked, so only its cost varies;
/// a conversation already held says what its hint does in its own <see cref="DefenseSessionDto.Hint"/>.
/// </param>
public record DefenseSessionListDto(
    IReadOnlyList<DefenseSessionDto> Sessions,
    DefenseLimitsDto Limits,
    bool NewConversationHintCostsPoints);
