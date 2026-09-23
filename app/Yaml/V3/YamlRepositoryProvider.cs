using Nevnet.Sitecore.Migration.Sdk;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml.V3
{
    public sealed class YamlRepositoryProvider : IRepositoryProvider
    {
        private readonly YamlProviderOptions options;

        public YamlRepositoryProvider(YamlProviderOptions options = null)
        {
            this.options = options ?? new YamlProviderOptions();
        }

        public string Name => "yaml";

        public async Task<IOpenRepositorySource> OpenAsync(
            RepositoryOpenRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrWhiteSpace(request.Source))
                throw new ArgumentException("A YAML source directory is required.", nameof(request));

            var rootPath = Path.GetFullPath(request.Source);
            if (!Directory.Exists(rootPath))
                throw new DirectoryNotFoundException($"YAML source directory not found: {rootPath}");

            return await YamlOpenRepositorySource.OpenAsync(
                rootPath,
                request.PersistedIndex,
                options.GetNormalizationSettings(),
                ResolveMaxConcurrentReads(request),
                cancellationToken).ConfigureAwait(false);
        }

        private int ResolveMaxConcurrentReads(RepositoryOpenRequest request)
        {
            var configured = options.GetMaxConcurrentReads();
            if (request.ProviderOptions == null ||
                !request.ProviderOptions.TryGetValue("maxConcurrentReads", out var value))
                return configured;

            if (!int.TryParse(value, out var parsed) || parsed <= 0)
                throw new ArgumentException("YAML provider option 'maxConcurrentReads' must be a positive integer.", nameof(request));
            return parsed;
        }
    }
}
