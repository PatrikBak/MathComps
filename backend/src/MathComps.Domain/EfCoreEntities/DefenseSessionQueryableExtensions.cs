namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// Extension methods for <see cref="IQueryable{T}"/> of <see cref="DefenseSession"/>.
/// </summary>
public static class DefenseSessionQueryableExtensions
{
    /// <summary>
    /// Orders conversations the way they are numbered: oldest first, and the ids break ties, so two started in the
    /// same instant keep one order between reads. A conversation's number is its place among one student's
    /// conversations against one target, counted from 1.
    /// </summary>
    /// <param name="source">The source queryable of conversations.</param>
    /// <returns>The conversations, oldest first.</returns>
    public static IQueryable<DefenseSession> InNumberOrder(this IQueryable<DefenseSession> source) =>
        // Oldest first, then by id
        source.OrderBy(session => session.CreatedAt).ThenBy(session => session.Id);
}
