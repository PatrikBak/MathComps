using MathComps.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Localization;

/// <summary>
/// Implementation of <see cref="IMetadataLocalizationService"/> that reads the hosted competitions' texts from the
/// database on every call, so what a declaration stored is what the next call sees, in whichever process makes it.
/// </summary>
/// <param name="dbContextFactory">Creates the context the texts are read on.</param>
public sealed class MetadataLocalizationService(IDbContextFactory<MathCompsDbContext> dbContextFactory)
    : IMetadataLocalizationService
{
    /// <inheritdoc />
    public async Task<TaxonomyRegistry> ReadRegistryAsync(CancellationToken cancellationToken = default)
    {
        // A fresh context for this read.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Every hosted competition's texts
        var texts = await dbContext.CompetitionTexts.AsNoTracking().ToListAsync(cancellationToken);

        // The files and the texts together.
        return new TaxonomyRegistry(texts);
    }
}
