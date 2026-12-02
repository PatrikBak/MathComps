using System.Text.Json.Serialization;

namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// Where one entrant's grade on one problem stands: a first pass, or final.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(OpenGradeDto), typeDiscriminator: "open")]
[JsonDerivedType(typeof(FinalGradeDto), typeDiscriminator: "final")]
public abstract record GradeStandingDto;

/// <summary>
/// A grade still a first pass, or one nobody has given yet.
/// </summary>
/// <param name="Grade">What the graders last wrote, or null while nobody has given a grade.</param>
public sealed record OpenGradeDto(GradeDto? Grade) : GradeStandingDto;

/// <summary>
/// A settled grade, which stays final.
/// </summary>
/// <param name="Grade"><inheritdoc cref="GradeDto" path="/summary"/></param>
public sealed record FinalGradeDto(GradeDto Grade) : GradeStandingDto;
