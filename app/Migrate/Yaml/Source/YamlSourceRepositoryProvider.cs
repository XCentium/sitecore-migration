using Nevnet.Sitecore.Migration.Source;
using Nevnet.Sitecore.Migration.Yaml.Source;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlSourceRepositoryProvider : ISourceRepositoryProvider
    {
        public string Name => "yaml";

        public async Task<ISourceRepository> CreateAsync(string rootPath, CancellationToken cancellationToken = default)
        {
            return await YamlSourceRepository.CreateAsync(rootPath, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IIndexableSourceRepository> CreateIndexableAsync(string rootPath, CancellationToken cancellationToken = default)
        {
            return await YamlSourceRepository.CreateAsync(rootPath, cancellationToken).ConfigureAwait(false);
        }

        public async Task<ISourceRepository> CreateFromIndexAsync(string indexFilePath, CancellationToken cancellationToken = default)
        {
            return await YamlSourceRepository.FromIndexAsync(indexFilePath, cancellationToken).ConfigureAwait(false);
        }
    }
}
