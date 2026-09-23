using System;
using System.Collections;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Hosting
{
    internal sealed class RuntimeRepositoryCollection : IRepositoryCollection
    {
        private readonly IReadOnlyDictionary<string, IItemRepository> repositories;

        public RuntimeRepositoryCollection(IReadOnlyDictionary<string, IItemRepository> repositories)
        {
            this.repositories = repositories ?? throw new ArgumentNullException(nameof(repositories));
        }

        public int Count => repositories.Count;

        public IItemRepository Get(string alias)
        {
            var repository = GetOrDefault(alias);
            if (repository == null)
                throw new KeyNotFoundException($"Repository alias '{alias}' is not configured.");
            return repository;
        }

        public IItemRepository GetOrDefault(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias))
                throw new ArgumentException("A repository alias is required.", nameof(alias));
            return repositories.TryGetValue(alias.Trim(), out var repository) ? repository : null;
        }

        public IEnumerator<IItemRepository> GetEnumerator() => repositories.Values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
