using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationRuntimeBuilder
    {
        private readonly Dictionary<string, IRepositoryProvider> providers =
            new Dictionary<string, IRepositoryProvider>(StringComparer.OrdinalIgnoreCase);

        public MigrationRuntimeBuilder AddProvider(IRepositoryProvider provider)
        {
            if (provider == null)
                throw new ArgumentNullException(nameof(provider));
            if (string.IsNullOrWhiteSpace(provider.Name))
                throw new ArgumentException("A provider name is required.", nameof(provider));

            var name = provider.Name.Trim();
            if (providers.ContainsKey(name))
                throw new InvalidOperationException($"Repository provider '{name}' is already registered.");
            providers.Add(name, provider);
            return this;
        }

        public MigrationRuntime Build()
        {
            return new MigrationRuntime(
                new Dictionary<string, IRepositoryProvider>(providers, StringComparer.OrdinalIgnoreCase));
        }
    }
}
