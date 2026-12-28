namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// Extension members for <see cref="DefenseReportCategory"/>.
/// </summary>
public static class DefenseReportCategoryExtensions
{
    extension(DefenseReportCategory category)
    {
        /// <summary>
        /// Whether the category names a way the reply went wrong, which leaves something to fix, as against praise,
        /// which leaves nothing.
        /// </summary>
        public bool NamesAFailure => category switch
        {
            DefenseReportCategory.Misunderstood
                or DefenseReportCategory.SaidSomethingWrong
                or DefenseReportCategory.GaveAway
                or DefenseReportCategory.MissedTheMistake
                or DefenseReportCategory.PointlessQuestion
                or DefenseReportCategory.Tone
                or DefenseReportCategory.Other => true,
            DefenseReportCategory.Praise => false,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown report category.")
        };
    }

    extension(DefenseReportCategory)
    {
        /// <summary>
        /// Every category naming a way the reply went wrong, as a list a query can test a column against.
        /// </summary>
        public static IReadOnlyList<DefenseReportCategory> Failures =>
            [.. Enum.GetValues<DefenseReportCategory>().Where(category => category.NamesAFailure)];
    }
}
