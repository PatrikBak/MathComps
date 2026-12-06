using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Selection;

/// <summary>
/// The whole problem selection: the categories it picks problems for and the ones its reader leads, how its reviewers
/// rate beauty and difficulty, its proposals, its boards, and the conversations reviewers held with the examiner
/// about the proposals.
/// </summary>
/// <param name="Categories">The categories the selection picks problems for, in the order they run.</param>
/// <param name="BeautyTop"><inheritdoc cref="Organization.BeautyTop" path="/summary"/></param>
/// <param name="RatesDifficultyPerCategory">
/// <inheritdoc cref="Organization.RatesDifficultyPerCategory" path="/summary"/>
/// </param>
/// <param name="DifficultyTop"><inheritdoc cref="Organization.DifficultyTop" path="/summary"/></param>
/// <param name="LeadCategories">
/// The <see cref="OrganizationCategory.Name"/> of each category the reader leads, in the order they run.
/// </param>
/// <param name="Proposals">
/// Every proposal in the selection, the set-aside ones included, lowest number first.
/// </param>
/// <param name="Boards">Every board, drafts and finalized ones alike, oldest first.</param>
/// <param name="Conversations">
/// Every conversation about a proposal in the selection, newest first: each one started before students were given
/// the proposal, and after that only the ones the organization's members start.
/// </param>
/// <param name="NeedsEveryLanguage">
/// <inheritdoc cref="Organization.NeedsEveryLanguage" path="/summary"/>
/// </param>
public record SelectionDto(
    IReadOnlyList<SelectionCategoryDto> Categories,
    int BeautyTop,
    bool RatesDifficultyPerCategory,
    int DifficultyTop,
    IReadOnlyList<string> LeadCategories,
    IReadOnlyList<ProposalDto> Proposals,
    IReadOnlyList<SelectionBoardDto> Boards,
    IReadOnlyList<ReviewConversationDto> Conversations,
    bool NeedsEveryLanguage);
