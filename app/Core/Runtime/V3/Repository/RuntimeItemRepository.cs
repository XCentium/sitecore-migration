using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Source;
using V3ItemRepository = Nevnet.Sitecore.Migration.Sdk.IItemRepository;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Repository
{
    public sealed class RuntimeItemRepository : V3ItemRepository, IAsyncDisposable, IProviderDiagnostics
    {
        private readonly Dictionary<Guid, RepositoryItem> itemsById;
        private readonly Dictionary<string, RepositoryItem> itemsByPath;
        private readonly Dictionary<Guid, RepositoryItem[]> childrenByParentId;
        private readonly IRepositoryFieldReader fieldReader;
        private readonly IOpenRepositorySource source;
        private readonly bool ownsSource;
        private int disposed;

        public RuntimeItemRepository(
            string alias,
            IOpenRepositorySource source,
            bool ownsSource = true)
            : this(alias, source, new DirectRepositoryFieldReader(source), ownsSource)
        {
        }

        internal RuntimeItemRepository(
            string alias,
            IOpenRepositorySource source,
            IRepositoryFieldReader fieldReader,
            bool ownsSource = true)
        {
            if (string.IsNullOrWhiteSpace(alias))
                throw new ArgumentException("A repository alias is required.", nameof(alias));

            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.fieldReader = fieldReader ?? throw new ArgumentNullException(nameof(fieldReader));
            this.ownsSource = ownsSource;
            Alias = alias.Trim();
            Identity = source.Identity ?? throw new RepositoryFormatException(
                $"Repository '{Alias}' did not provide an identity.");

            var records = source.IndexRecords ?? throw new RepositoryFormatException(
                $"Repository '{Alias}' did not provide index records.");

            itemsById = new Dictionary<Guid, RepositoryItem>(records.Count);
            itemsByPath = new Dictionary<string, RepositoryItem>(records.Count, RepositoryPath.Comparer);

            foreach (var record in records)
                AddRecord(record);

            childrenByParentId = BuildChildrenIndex(itemsById.Values);
            ValidateParentGraph();
        }

        public string Alias { get; }
        public RepositoryIdentity Identity { get; }
        public int ItemCount => itemsById.Count;

        public ProviderDiagnosticsSnapshot GetProviderDiagnostics()
        {
            ThrowIfDisposed();
            return source is IProviderDiagnostics diagnostics
                ? diagnostics.GetProviderDiagnostics()
                : ProviderDiagnosticsSnapshot.Empty;
        }

        public IndexedItem FindById(Guid id)
        {
            ThrowIfDisposed();
            return itemsById.TryGetValue(id, out var item) ? item.Item : null;
        }

        public IndexedItem FindByPath(string path)
        {
            ThrowIfDisposed();
            var normalizedPath = RepositoryPath.Normalize(path, nameof(path));
            return itemsByPath.TryGetValue(normalizedPath, out var item) ? item.Item : null;
        }

        public ItemQueryResult ExecuteQuery(ItemQuery query)
        {
            ThrowIfDisposed();
            if (query == null)
                throw new ArgumentNullException(nameof(query));
            if (query.Traversal != ItemTraversal.ParentFirst)
                throw new ArgumentOutOfRangeException(nameof(query), query.Traversal, "The traversal mode is not supported.");
            if (query.DuplicateHandling != DuplicateItemHandling.Preserve &&
                query.DuplicateHandling != DuplicateItemHandling.FirstMatch &&
                query.DuplicateHandling != DuplicateItemHandling.Throw)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(query),
                    query.DuplicateHandling,
                    "The duplicate-item policy is not supported.");
            }
            if (query.Scopes == null || query.Scopes.Count == 0)
                throw new ArgumentException("At least one item path scope is required.", nameof(query));

            var contexts = new List<IItemContext>();
            var firstMatches = new Dictionary<Guid, QueryMatch>();
            var globalFilter = new MetadataFilterMatcher(query.Filter);

            for (var scopeIndex = 0; scopeIndex < query.Scopes.Count; scopeIndex++)
            {
                var scope = query.Scopes[scopeIndex] ?? throw new ArgumentException(
                    $"Path scope {scopeIndex} is null.", nameof(query));
                if (scope.Roots == null || scope.Roots.Count == 0)
                    throw new ArgumentException($"Path scope {scopeIndex} has no roots.", nameof(query));

                var roots = scope.Roots
                    .Select((root, pathIndex) => ResolveRequiredRoot(root, $"path {pathIndex} in scope {scopeIndex}"))
                    .ToArray();
                var excludedIdsByPath = ResolveExclusions(scope, roots, scopeIndex);
                var scopeFilter = new MetadataFilterMatcher(scope.Filter);

                for (var pathIndex = 0; pathIndex < roots.Length; pathIndex++)
                {
                    var root = roots[pathIndex];
                    var excludedIds = excludedIdsByPath[pathIndex];

                    foreach (var candidate in EnumerateScope(root, scope.Scope))
                    {
                        if (excludedIds.Contains(candidate.Item.Id))
                            continue;
                        if (!scopeFilter.Matches(candidate.Item) || scope.Predicate?.Invoke(candidate.Item) == false)
                            continue;
                        if (!globalFilter.Matches(candidate.Item) || query.Predicate?.Invoke(candidate.Item) == false)
                            continue;

                        if (firstMatches.TryGetValue(candidate.Item.Id, out var firstMatch))
                        {
                            if (query.DuplicateHandling == DuplicateItemHandling.FirstMatch)
                                continue;
                            if (query.DuplicateHandling == DuplicateItemHandling.Throw)
                            {
                                throw new InvalidOperationException(
                                    $"Item '{candidate.Item.Path}' ({candidate.Item.Id:B}) in repository '{Alias}' matched " +
                                    $"scope {firstMatch.ScopeIndex}, path {firstMatch.PathIndex} ('{firstMatch.RootPath}') and " +
                                    $"scope {scopeIndex}, path {pathIndex} ('{root.Item.Path}').");
                            }
                        }
                        else
                        {
                            firstMatches.Add(candidate.Item.Id, new QueryMatch(scopeIndex, pathIndex, root.Item.Path));
                        }

                        contexts.Add(new RuntimeItemContext(
                            candidate.Item,
                            root.Item,
                            this,
                            scopeIndex,
                            pathIndex,
                            contexts.Count));
                    }
                }
            }

            return new ItemQueryResult(query, this, contexts);
        }

        public ValueTask<IItemFields> GetFieldsAsync(
            Guid itemId,
            FieldReadOptions options = null,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            var item = ResolveRequiredItem(itemId);
            cancellationToken.ThrowIfCancellationRequested();
            return fieldReader.ReadAsync(
                itemId,
                item.Locator,
                options ?? FieldReadOptions.Default,
                cancellationToken);
        }

        public ValueTask<string> GetBlobValueAsync(
            Guid itemId,
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            var item = ResolveRequiredItem(itemId);
            cancellationToken.ThrowIfCancellationRequested();
            return source.LoadBlobValueAsync(item.Locator, language, version, cancellationToken);
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0 || !ownsSource)
                return default;

            return source.DisposeAsync();
        }

        private void AddRecord(ProviderIndexRecord record)
        {
            if (record == null)
                throw new RepositoryFormatException($"Repository '{Alias}' contains a null index record.");

            string normalizedPath;
            try
            {
                normalizedPath = RepositoryPath.Normalize(record.Path, nameof(record.Path));
            }
            catch (ArgumentException exception)
            {
                throw new RepositoryFormatException(
                    $"Repository '{Alias}' contains an invalid path for item '{record.Id:B}'.",
                    exception);
            }

            var indexedItem = new IndexedItem(
                Alias,
                record.Id,
                record.ParentId,
                record.TemplateId,
                record.Name,
                normalizedPath);
            var item = new RepositoryItem(indexedItem, record.Locator);

            if (itemsById.TryGetValue(record.Id, out var duplicateId))
            {
                throw new RepositoryFormatException(
                    $"Repository '{Alias}' contains duplicate item ID '{record.Id:B}' at " +
                    $"'{duplicateId.Item.Path}' and '{normalizedPath}'.");
            }

            if (itemsByPath.TryGetValue(normalizedPath, out var duplicatePath))
            {
                throw new RepositoryFormatException(
                    $"Repository '{Alias}' contains duplicate item path '{normalizedPath}' for " +
                    $"'{duplicatePath.Item.Id:B}' and '{record.Id:B}'.");
            }

            itemsById.Add(record.Id, item);
            itemsByPath.Add(normalizedPath, item);
        }

        private static Dictionary<Guid, RepositoryItem[]> BuildChildrenIndex(IEnumerable<RepositoryItem> items)
        {
            return items
                .GroupBy(item => item.Item.ParentId)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .OrderBy(item => item.Item.Path, RepositoryPath.Comparer)
                        .ThenBy(item => item.Item.Id)
                        .ToArray());
        }

        private void ValidateParentGraph()
        {
            foreach (var item in itemsById.Values)
            {
                var visited = new HashSet<Guid>();
                var current = item;

                while (current != null && current.Item.ParentId != Guid.Empty)
                {
                    if (!visited.Add(current.Item.Id))
                    {
                        throw new RepositoryFormatException(
                            $"Repository '{Alias}' contains a parent cycle involving item " +
                            $"'{current.Item.Path}' ({current.Item.Id:B}).");
                    }

                    itemsById.TryGetValue(current.Item.ParentId, out current);
                }
            }
        }

        private HashSet<Guid>[] ResolveExclusions(
            ItemPathScope pathScope,
            RepositoryItem[] pathRoots,
            int scopeIndex)
        {
            var excludedIdsByPath = pathRoots.Select(_ => new HashSet<Guid>()).ToArray();
            var exclusions = pathScope.Exclusions ?? Array.Empty<ItemExclusionScope>();

            for (var exclusionIndex = 0; exclusionIndex < exclusions.Count; exclusionIndex++)
            {
                var exclusion = exclusions[exclusionIndex] ?? throw new ArgumentException(
                    $"Exclusion scope {exclusionIndex} in path scope {scopeIndex} is null.",
                    nameof(pathScope));
                if (exclusion.Roots == null || exclusion.Roots.Count == 0)
                {
                    throw new ArgumentException(
                        $"Exclusion scope {exclusionIndex} in path scope {scopeIndex} has no roots.",
                        nameof(pathScope));
                }

                var exclusionFilter = new MetadataFilterMatcher(exclusion.Filter);
                for (var exclusionPathIndex = 0; exclusionPathIndex < exclusion.Roots.Count; exclusionPathIndex++)
                {
                    var exclusionRoot = ResolveRequiredRoot(
                        exclusion.Roots[exclusionPathIndex],
                        $"path {exclusionPathIndex} in exclusion scope {exclusionIndex} of path scope {scopeIndex}");
                    var matchedPath = false;

                    for (var pathIndex = 0; pathIndex < pathRoots.Length; pathIndex++)
                    {
                        if (!IsSelfOrDescendant(exclusionRoot, pathRoots[pathIndex]))
                            continue;

                        matchedPath = true;
                        foreach (var excluded in EnumerateScope(exclusionRoot, exclusion.Scope))
                        {
                            if (!exclusionFilter.Matches(excluded.Item) ||
                                exclusion.Predicate?.Invoke(excluded.Item) == false)
                            {
                                continue;
                            }

                            excludedIdsByPath[pathIndex].Add(excluded.Item.Id);
                        }
                    }

                    if (!matchedPath)
                    {
                        throw new ArgumentException(
                            $"Exclusion root '{exclusionRoot.Item.Path}' must equal or descend from at least one root " +
                            $"in path scope {scopeIndex}.",
                            nameof(pathScope));
                    }
                }
            }

            return excludedIdsByPath;
        }

        private RepositoryItem ResolveRequiredRoot(ItemRoot root, string description)
        {
            if (root == null)
                throw new ArgumentException($"The {description} has no root.", nameof(root));

            RepositoryItem item;
            if (root.Id.HasValue)
            {
                itemsById.TryGetValue(root.Id.Value, out item);
            }
            else if (root.Path != null)
            {
                var path = RepositoryPath.Normalize(root.Path, nameof(root.Path));
                itemsByPath.TryGetValue(path, out item);
            }
            else
            {
                throw new ArgumentException($"The {description} root has neither an ID nor a path.", nameof(root));
            }

            if (item == null)
            {
                var value = root.Id.HasValue ? root.Id.Value.ToString("B") : root.Path;
                throw new InvalidOperationException(
                    $"The {description} root '{value}' does not exist in repository '{Alias}'.");
            }

            return item;
        }

        private RepositoryItem ResolveRequiredItem(Guid itemId)
        {
            if (!itemsById.TryGetValue(itemId, out var item))
            {
                throw new KeyNotFoundException(
                    $"Item '{itemId:B}' does not exist in repository '{Alias}'.");
            }

            return item;
        }

        private IEnumerable<RepositoryItem> EnumerateScope(RepositoryItem root, ItemScope scope)
        {
            switch (scope)
            {
                case ItemScope.RootOnly:
                    yield return root;
                    yield break;

                case ItemScope.ChildrenOnly:
                    foreach (var child in GetChildren(root.Item.Id))
                        yield return child;
                    yield break;

                case ItemScope.DescendantsOnly:
                    foreach (var descendant in EnumerateDescendants(root))
                        yield return descendant;
                    yield break;

                case ItemScope.RootAndChildren:
                    yield return root;
                    foreach (var child in GetChildren(root.Item.Id))
                        yield return child;
                    yield break;

                case ItemScope.RootAndDescendants:
                    yield return root;
                    foreach (var descendant in EnumerateDescendants(root))
                        yield return descendant;
                    yield break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(scope), scope, "The item scope is not supported.");
            }
        }

        private IEnumerable<RepositoryItem> EnumerateDescendants(RepositoryItem root)
        {
            foreach (var child in GetChildren(root.Item.Id))
            {
                yield return child;

                foreach (var descendant in EnumerateDescendants(child))
                    yield return descendant;
            }
        }

        private RepositoryItem[] GetChildren(Guid parentId)
        {
            return childrenByParentId.TryGetValue(parentId, out var children)
                ? children
                : Array.Empty<RepositoryItem>();
        }

        private bool IsSelfOrDescendant(RepositoryItem item, RepositoryItem possibleAncestor)
        {
            var current = item;
            while (current != null)
            {
                if (current.Item.Id == possibleAncestor.Item.Id)
                    return true;

                itemsById.TryGetValue(current.Item.ParentId, out current);
            }

            return false;
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref disposed) != 0)
                throw new ObjectDisposedException(nameof(RuntimeItemRepository));
        }

        private sealed class RepositoryItem
        {
            internal RepositoryItem(IndexedItem item, ProviderItemLocator locator)
            {
                Item = item;
                Locator = locator;
            }

            internal IndexedItem Item { get; }
            internal ProviderItemLocator Locator { get; }
        }

        private sealed class QueryMatch
        {
            internal QueryMatch(int scopeIndex, int pathIndex, string rootPath)
            {
                ScopeIndex = scopeIndex;
                PathIndex = pathIndex;
                RootPath = rootPath;
            }

            internal int ScopeIndex { get; }
            internal int PathIndex { get; }
            internal string RootPath { get; }
        }

        private sealed class DirectRepositoryFieldReader : IRepositoryFieldReader
        {
            private readonly IOpenRepositorySource source;

            internal DirectRepositoryFieldReader(IOpenRepositorySource source)
            {
                this.source = source ?? throw new ArgumentNullException(nameof(source));
            }

            public ValueTask<IItemFields> ReadAsync(
                Guid itemId,
                ProviderItemLocator locator,
                FieldReadOptions options,
                CancellationToken cancellationToken)
            {
                return source.LoadFieldsAsync(locator, cancellationToken);
            }
        }
    }
}
