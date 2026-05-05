using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public interface IItemRepositoryProvider
    {
        string Name { get; }

        Task<IItemRepository> CreateAsync(string rootPath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default);
        Task<IIndexableItemRepository> CreateIndexableAsync(string rootPath, CancellationToken cancellationToken = default);
        Task<IItemRepository> CreateFromIndexAsync(string indexFilePath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default);
    }
}
