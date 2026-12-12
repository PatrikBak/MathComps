namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// One model id as the chat endpoint lists it: who serves it, under what name, and until when.
/// </summary>
/// <param name="Host">Who serves it: a route's host, or the maker of a model on its own, which the endpoint may hand
/// to any host carrying it.</param>
/// <param name="ModelName">The name the host knows the model by.</param>
/// <param name="RetiresOn">The day it stops being served, or null when the endpoint gives none.</param>
internal sealed record EndpointModelListing(string Host, string ModelName, DateOnly? RetiresOn);
