using MathComps.Domain.EfCoreEntities;
using MathComps.Shared.Cli;

namespace MathComps.Api.Tests;

/// <summary>
/// Guards that the web and its e2e fake hold a proposal rating to the backend's scales: their lowest score, and the
/// steps one whole score is cut into. Each scale's top is its organization's, which the selection read carries.
/// </summary>
/// <remarks>
/// The floor and the steps live three times on purpose: the score bar moves a score along them as it is being set,
/// the fake refuses what the backend refuses without importing the app's copy, and neither can read a C# constant.
/// Drift is the failure that matters, because a score the bar offers is then refused with the bar still showing it,
/// and a fake drifting with the app lets every e2e test over it pass.
/// </remarks>
public class RatingScaleParityTests
{
    /// <summary>
    /// The web's module holding the rating scale.
    /// </summary>
    private static string RatingScalePath => RepoPaths.Resolve(
        "web", "src", "components", "features", "problem-selection", "model", "rating-scale.ts");

    /// <summary>
    /// The e2e fake reading the scores a rating's write carries.
    /// </summary>
    private static string RatingWritesFakePath =>
        RepoPaths.Resolve("web", "e2e", "support", "selection-rating-writes.ts");

    /// <summary>
    /// The web's scale is the backend's.
    /// </summary>
    [Fact]
    public void Ts_scale_matches_the_backend() =>
        // The web scale's floor and its steps per score are the backend's
        AssertScaleMatches(RatingScalePath);

    /// <summary>
    /// The e2e fake's scale is the backend's.
    /// </summary>
    [Fact]
    public void E2e_fake_scale_matches_the_backend() =>
        // The fake refuses exactly the scores the backend refuses
        AssertScaleMatches(RatingWritesFakePath);

    /// <summary>
    /// Asserts that a web module declares the backend's rating scale.
    /// </summary>
    /// <param name="path">The module.</param>
    private static void AssertScaleMatches(string path)
    {
        // The lowest score
        Assert.Equal(ProposalRating.MinScore.ToString(), WebSource.ReadConstant(path, "MIN_SCORE"));

        // And the steps one whole score is cut into
        Assert.Equal(ProposalRating.StepsPerPoint.ToString(), WebSource.ReadConstant(path, "STEPS_PER_POINT"));
    }
}
