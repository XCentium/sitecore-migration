using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceRepositoryProvider
    {
        string Name { get; }

        Task<ISourceRepository> CreateAsync(string rootPath, string databaseName = "web_legacy", CancellationToken cancellationToken = default);
        Task<IIndexableSourceRepository> CreateIndexableAsync(string rootPath, string databaseName = "web_legacy", CancellationToken cancellationToken = default);
        Task<ISourceRepository> CreateFromIndexAsync(string indexFilePath, CancellationToken cancellationToken = default);
    }
}
