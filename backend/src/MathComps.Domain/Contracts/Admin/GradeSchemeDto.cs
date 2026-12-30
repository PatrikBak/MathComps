namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// A marking scheme a problem's solutions were graded by.
/// </summary>
/// <param name="Text"><inheritdoc cref="EfCoreEntities.PreGrading.Scheme" path="/summary"/></param>
/// <param name="Since">When the first run of the unbroken stretch grading by this text finished.</param>
public record GradeSchemeDto(string Text, DateTimeOffset Since);
