namespace MathComps.Infrastructure.Services.Ai;

/// <summary>
/// Which entry of a call's chain, the model it routes to followed by its fallbacks, answered the call.
/// </summary>
internal enum ChainLink
{
    /// <summary>
    /// The model the call routes to.
    /// </summary>
    Primary,

    /// <summary>
    /// A fallback with another one still behind it.
    /// </summary>
    Fallback,

    /// <summary>
    /// The chain's final fallback, with nothing left behind it.
    /// </summary>
    LastFallback,

    /// <summary>
    /// A route matching no entry of the chain.
    /// </summary>
    Unlisted,

    /// <summary>
    /// A reply that reports no route, as one the endpoint answers from its cache.
    /// </summary>
    Unreported,
}
