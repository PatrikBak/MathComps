using System.Text.Json.Serialization;

namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// Where one entrant's grade on one problem stands on the board: open, with whoever holds it, or final, which
/// nobody holds.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(OpenGradeCellDto), typeDiscriminator: "open")]
[JsonDerivedType(typeof(FinalGradeCellDto), typeDiscriminator: "final")]
public abstract record GradeCellDto;

/// <summary>
/// An <see cref="OpenGradeDto"/>, with the claim a grader may hold on it.
/// </summary>
/// <param name="Grade"><inheritdoc cref="OpenGradeDto" path="/param[@name='Grade']"/></param>
/// <param name="Claim">The claim a grader holds on the grade, or null while nobody holds one.</param>
public sealed record OpenGradeCellDto(GradeDto? Grade, GradeClaimDto? Claim) : GradeCellDto;

/// <inheritdoc cref="FinalGradeDto" path="/summary"/>
/// <param name="Grade"><inheritdoc cref="GradeDto" path="/summary"/></param>
public sealed record FinalGradeCellDto(GradeDto Grade) : GradeCellDto;
