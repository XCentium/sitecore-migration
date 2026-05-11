using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public interface IIndexableItemRepository : IItemRepository
    {
        Task<string> SaveIndexAsync(string indexFilePath, CancellationToken cancellationToken = default);
    }
}
