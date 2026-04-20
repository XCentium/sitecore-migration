using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface IIndexableSourceRepository : ISourceRepository
    {
        Task<string> SaveIndexAsync(string indexFilePath, CancellationToken cancellationToken = default);
    }
}
