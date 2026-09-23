using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationJobOptions
    {
        public string MigrationName { get; set; }
        public string OutputFolder { get; set; }
        public IReadOnlyList<RepositoryDefinition> Repositories { get; set; } = Array.Empty<RepositoryDefinition>();
        public FieldCacheOptions FieldCache { get; set; } = FieldCacheOptions.Default;
        public IReadOnlyDictionary<string, FieldCacheOptions> RepositoryFieldCaches { get; set; }

        internal MigrationSessionOptions ToSessionOptions()
        {
            return new MigrationSessionOptions
            {
                Repositories = Repositories,
                FieldCache = FieldCache,
                RepositoryFieldCaches = RepositoryFieldCaches
            };
        }
    }

    public sealed class MigrationSessionOptions
    {
        public IReadOnlyList<RepositoryDefinition> Repositories { get; set; } = Array.Empty<RepositoryDefinition>();
        public IReadOnlyList<RepositoryRegistration> ExistingRepositories { get; set; } = Array.Empty<RepositoryRegistration>();
        public FieldCacheOptions FieldCache { get; set; } = FieldCacheOptions.Default;
        public IReadOnlyDictionary<string, FieldCacheOptions> RepositoryFieldCaches { get; set; }
    }

    public sealed class RepositoryRegistration
    {
        public IItemRepository Repository { get; set; }
        public bool DisposeWithSession { get; set; }

        public static RepositoryRegistration Borrow(IItemRepository repository)
            => new RepositoryRegistration { Repository = repository, DisposeWithSession = false };

        public static RepositoryRegistration Own(IItemRepository repository)
            => new RepositoryRegistration { Repository = repository, DisposeWithSession = true };
    }

    public sealed class RepositoryDefinition
    {
        public string Alias { get; set; }
        public string ProviderName { get; set; }
        public string SourcePath { get; set; }
        public string IndexPath { get; set; }
        public string IndexOutputPath { get; set; }
        public IReadOnlyDictionary<string, string> ProviderOptions { get; set; }

        public static RepositoryDefinition Create(string alias, string providerName, string source)
        {
            return new RepositoryDefinition { Alias = alias, ProviderName = providerName, SourcePath = source };
        }

        public static RepositoryDefinition Source(string providerName, string source)
        {
            return Create("source", providerName, source);
        }

        public static RepositoryDefinition Target(string providerName, string source)
        {
            return Create("target", providerName, source);
        }
    }
}
