namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// A model id that is going away, or already gone.
/// </summary>
/// <param name="ModelId">The id, a route or a model on its own.</param>
public abstract record ModelRetirementFinding(string ModelId);

/// <summary>
/// A model id with a retirement day coming up, or already past.
/// </summary>
/// <param name="ModelId"><inheritdoc cref="ModelRetirementFinding" path="/param[@name='ModelId']"/></param>
/// <param name="RetiresOn">The earliest day a list gives for it.</param>
/// <param name="Source">The list giving that day.</param>
public sealed record RetiringModel(string ModelId, DateOnly RetiresOn, ModelCatalogueKind Source)
    : ModelRetirementFinding(ModelId);

/// <summary>
/// A model id the chat endpoint's own list no longer carries, so a call naming it has nothing to route to.
/// </summary>
/// <param name="ModelId"><inheritdoc cref="ModelRetirementFinding" path="/param[@name='ModelId']"/></param>
public sealed record UnlistedModel(string ModelId) : ModelRetirementFinding(ModelId);
