using MathComps.Domain.Taxonomy;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// Reads the paths out of the taxonomy structure.
/// </summary>
public static class StructurePaths
{
    /// <summary>
    /// Every path at or below the given structure nodes, each node's path ahead of everything below it.
    /// </summary>
    /// <param name="nodes">The nodes to start at, all hanging off the same parent.</param>
    /// <param name="parentPath">The path of the node above them, or null at the roots.</param>
    /// <returns>The paths, root-first.</returns>
    public static IEnumerable<string> Under(IEnumerable<SharedNode> nodes, string? parentPath) =>
        // Each node, with everything that hangs off it
        nodes.SelectMany(node =>
        {
            // Where this node sits
            var path = TaxonomySlugs.ComposePath(parentPath, node.Slug);

            // Its own path, ahead of everything below it
            return Under(node.Children ?? [], path).Prepend(path);
        });
}
