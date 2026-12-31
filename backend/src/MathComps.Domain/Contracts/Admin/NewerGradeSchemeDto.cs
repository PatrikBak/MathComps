namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// The scheme a problem stands under now, where it says something else than the one a proposal was made by.
/// </summary>
/// <param name="Text"><inheritdoc cref="GradeSchemeDto" path="/param[@name='Text']"/></param>
/// <param name="Since"><inheritdoc cref="GradeSchemeDto" path="/param[@name='Since']"/></param>
/// <param name="IsNew">Whether the grader reading it has yet to open this change.</param>
public record NewerGradeSchemeDto(string Text, DateTimeOffset Since, bool IsNew) : GradeSchemeDto(Text, Since);
