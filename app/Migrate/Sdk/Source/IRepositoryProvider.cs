using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public interface IRepositoryProvider
    {
        string Name { get; }

        Task<IItemRepository> CreateAsync(string rootPath, object options = null, CancellationToken cancellationToken = default);
        Task<IIndexableItemRepository> CreateIndexableAsync(string rootPath, object options = null, CancellationToken cancellationToken = default);
        Task<IItemRepository> CreateFromIndexAsync(string indexFilePath, object options = null, CancellationToken cancellationToken = default);
    }
}

