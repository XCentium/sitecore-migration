using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceRepositoryProvider
    {
        string Name { get; }

        Task<ISourceRepository> CreateAsync(string rootPath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default);
        Task<IIndexableSourceRepository> CreateIndexableAsync(string rootPath, CancellationToken cancellationToken = default);
        Task<ISourceRepository> CreateFromIndexAsync(string indexFilePath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default);
    }
}
