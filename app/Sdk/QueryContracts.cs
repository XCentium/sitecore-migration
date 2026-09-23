using System;
using System.Collections.Generic;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Sdk
{
    public enum ItemScope
    {
        RootOnly,
        ChildrenOnly,
        DescendantsOnly,
        RootAndChildren,
        RootAndDescendants
    }

    public enum ItemTraversal
    {
        ParentFirst
    }

    public enum DuplicateItemHandling
    {
        Preserve,
        FirstMatch,
        Throw
    }

    public sealed class IndexedItem : IEquatable<IndexedItem>
    {
        public IndexedItem(
            string repositoryAlias,
            Guid id,
            Guid parentId,
            Guid templateId,
            string name,
            string path)
        {
            if (string.IsNullOrWhiteSpace(repositoryAlias))
                throw new ArgumentException("A repository alias is required.", nameof(repositoryAlias));
            if (id == Guid.Empty)
                throw new ArgumentException("An item ID is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An item name is required.", nameof(name));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("An item path is required.", nameof(path));

            RepositoryAlias = repositoryAlias.Trim();
            Id = id;
            ParentId = parentId;
            TemplateId = templateId;
            Name = name;
            Path = path;
        }

        public string RepositoryAlias { get; }
        public Guid Id { get; }
        public Guid ParentId { get; }
        public Guid TemplateId { get; }
        public string Name { get; }
        public string Path { get; }

        public bool Equals(IndexedItem other)
        {
            return other != null
                && Id == other.Id
                && string.Equals(RepositoryAlias, other.RepositoryAlias, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object obj) => Equals(obj as IndexedItem);
        public override int GetHashCode() => unchecked((StringComparer.OrdinalIgnoreCase.GetHashCode(RepositoryAlias) * 397) ^ Id.GetHashCode());
        public override string ToString() => Path;
    }

    public sealed class ItemRoot
    {
        private ItemRoot(Guid? id, string path)
        {
            Id = id;
            Path = path;
        }

        public Guid? Id { get; }
        public string Path { get; }

        public static ItemRoot FromId(Guid id)
        {
            if (id == Guid.Empty)
                throw new ArgumentException("A root item ID is required.", nameof(id));
            return new ItemRoot(id, null);
        }

        public static ItemRoot FromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A root item path is required.", nameof(path));
            return new ItemRoot(null, path);
        }
    }

    public sealed class ItemMetadataFilter
    {
        private IReadOnlyCollection<Guid> includeItemIds;
        private IReadOnlyCollection<Guid> excludeItemIds;
        private IReadOnlyCollection<Guid> includeTemplateIds;
        private IReadOnlyCollection<Guid> excludeTemplateIds;

        public IReadOnlyCollection<Guid> IncludeItemIds { get => includeItemIds; init => includeItemIds = Freeze(value); }
        public IReadOnlyCollection<Guid> ExcludeItemIds { get => excludeItemIds; init => excludeItemIds = Freeze(value); }
        public IReadOnlyCollection<Guid> IncludeTemplateIds { get => includeTemplateIds; init => includeTemplateIds = Freeze(value); }
        public IReadOnlyCollection<Guid> ExcludeTemplateIds { get => excludeTemplateIds; init => excludeTemplateIds = Freeze(value); }
        public string NameEquals { get; init; }
        public string PathEquals { get; init; }

        public static ItemMetadataFilter TemplateIn(params Guid[] templateIds)
        {
            return new ItemMetadataFilter { IncludeTemplateIds = templateIds ?? Array.Empty<Guid>() };
        }

        public static ItemMetadataFilter ItemNotIn(IEnumerable<Guid> itemIds)
        {
            return new ItemMetadataFilter { ExcludeItemIds = itemIds?.ToArray() ?? Array.Empty<Guid>() };
        }

        private static IReadOnlyCollection<Guid> Freeze(IEnumerable<Guid> values)
            => values == null ? null : Array.AsReadOnly(values.ToArray());
    }

    public sealed class ItemExclusionScope
    {
        private IReadOnlyList<ItemRoot> roots = Array.Empty<ItemRoot>();

        public IReadOnlyList<ItemRoot> Roots { get => roots; init => roots = Freeze(value); }
        public ItemScope Scope { get; init; } = ItemScope.RootAndDescendants;
        public ItemMetadataFilter Filter { get; init; }
        public Func<IndexedItem, bool> Predicate { get; init; }

        private static IReadOnlyList<ItemRoot> Freeze(IEnumerable<ItemRoot> values)
            => values == null ? Array.Empty<ItemRoot>() : Array.AsReadOnly(values.ToArray());
    }

    public sealed class ItemPathScope
    {
        private IReadOnlyList<ItemRoot> roots = Array.Empty<ItemRoot>();
        private IReadOnlyList<ItemExclusionScope> exclusions = Array.Empty<ItemExclusionScope>();

        public IReadOnlyList<ItemRoot> Roots { get => roots; init => roots = Freeze(value); }
        public ItemScope Scope { get; init; } = ItemScope.RootAndDescendants;
        public IReadOnlyList<ItemExclusionScope> Exclusions { get => exclusions; init => exclusions = Freeze(value); }
        public ItemMetadataFilter Filter { get; init; }
        public Func<IndexedItem, bool> Predicate { get; init; }

        private static IReadOnlyList<T> Freeze<T>(IEnumerable<T> values)
            => values == null ? Array.Empty<T>() : Array.AsReadOnly(values.ToArray());
    }

    public sealed class ItemQuery
    {
        private IReadOnlyList<ItemPathScope> scopes = Array.Empty<ItemPathScope>();

        public IReadOnlyList<ItemPathScope> Scopes { get => scopes; init => scopes = value == null ? Array.Empty<ItemPathScope>() : Array.AsReadOnly(value.ToArray()); }
        public ItemMetadataFilter Filter { get; init; }
        public Func<IndexedItem, bool> Predicate { get; init; }
        public DuplicateItemHandling DuplicateHandling { get; init; } = DuplicateItemHandling.Preserve;
        public ItemTraversal Traversal { get; init; } = ItemTraversal.ParentFirst;

        public static ItemQueryBuilder Create() => new ItemQueryBuilder();
        public static ItemQueryBuilder From(params ItemPathScope[] scopes) => new ItemQueryBuilder(scopes);
    }

    public sealed class ItemQueryBuilder
    {
        private readonly List<ItemPathScope> scopes = new List<ItemPathScope>();
        private Func<IndexedItem, bool> combinedPredicate;
        private ItemMetadataFilter combinedFilter;
        private DuplicateItemHandling duplicateHandling = DuplicateItemHandling.Preserve;
        private ItemTraversal traversal = ItemTraversal.ParentFirst;

        public ItemQueryBuilder()
        {
        }

        internal ItemQueryBuilder(IEnumerable<ItemPathScope> initialScopes)
        {
            if (initialScopes != null)
                scopes.AddRange(initialScopes);
        }

        public ItemPathScopeBuilder Path(params string[] paths)
        {
            return AddScope(CreateRoots(paths, nameof(paths)));
        }

        public ItemQueryBuilder WhereAll(Func<IndexedItem, bool> predicate)
        {
            combinedPredicate = Combine(combinedPredicate, predicate ?? throw new ArgumentNullException(nameof(predicate)));
            return this;
        }

        public ItemQueryBuilder WhereAll(ItemMetadataFilter filter)
        {
            combinedFilter = filter ?? throw new ArgumentNullException(nameof(filter));
            return this;
        }

        public ItemQueryBuilder WithTraversal(ItemTraversal value)
        {
            traversal = value;
            return this;
        }

        public ItemQueryBuilder DistinctItems()
        {
            duplicateHandling = DuplicateItemHandling.FirstMatch;
            return this;
        }

        public ItemQueryBuilder ThrowOnDuplicateItems()
        {
            duplicateHandling = DuplicateItemHandling.Throw;
            return this;
        }

        public ItemQuery Build()
        {
            if (scopes.Count == 0)
                throw new InvalidOperationException("At least one item path scope is required.");

            return new ItemQuery
            {
                Scopes = scopes.ToArray(),
                Filter = combinedFilter,
                Predicate = combinedPredicate,
                DuplicateHandling = duplicateHandling,
                Traversal = traversal
            };
        }

        internal static Func<IndexedItem, bool> Combine(
            Func<IndexedItem, bool> first,
            Func<IndexedItem, bool> second)
        {
            return first == null ? second : item => first(item) && second(item);
        }

        internal static ItemRoot[] CreateRoots(string[] paths, string parameterName)
        {
            if (paths == null)
                throw new ArgumentNullException(parameterName);
            if (paths.Length == 0)
                throw new ArgumentException("At least one path is required.", parameterName);
            return paths.Select(ItemRoot.FromPath).ToArray();
        }

        internal ItemPathScopeBuilder AddScope(ItemRoot[] roots)
        {
            scopes.Add(new ItemPathScope { Roots = roots });
            return new ItemPathScopeBuilder(this, scopes.Count - 1);
        }

        internal ItemPathScope GetScope(int index) => scopes[index];
        internal void SetScope(int index, ItemPathScope scope) => scopes[index] = scope;

    }

    public sealed class ItemPathScopeBuilder
    {
        private readonly ItemQueryBuilder query;
        private readonly int scopeIndex;

        internal ItemPathScopeBuilder(ItemQueryBuilder query, int scopeIndex)
        {
            this.query = query;
            this.scopeIndex = scopeIndex;
        }

        public ItemPathScopeBuilder RootOnly() => WithScope(ItemScope.RootOnly);
        public ItemPathScopeBuilder ChildrenOnly() => WithScope(ItemScope.ChildrenOnly);
        public ItemPathScopeBuilder DescendantsOnly() => WithScope(ItemScope.DescendantsOnly);
        public ItemPathScopeBuilder RootAndChildren() => WithScope(ItemScope.RootAndChildren);
        public ItemPathScopeBuilder RootAndDescendants() => WithScope(ItemScope.RootAndDescendants);

        public ItemPathScopeBuilder Where(Func<IndexedItem, bool> predicate)
        {
            if (predicate == null)
                throw new ArgumentNullException(nameof(predicate));
            var scope = query.GetScope(scopeIndex);
            query.SetScope(scopeIndex, Copy(scope, predicate: ItemQueryBuilder.Combine(scope.Predicate, predicate)));
            return this;
        }

        public ItemPathScopeBuilder Where(ItemMetadataFilter filter)
        {
            var scope = query.GetScope(scopeIndex);
            query.SetScope(scopeIndex, Copy(scope, filter: filter ?? throw new ArgumentNullException(nameof(filter))));
            return this;
        }

        public ItemExclusionScopeBuilder ExcludePath(params string[] paths)
        {
            return AddExclusion(ItemQueryBuilder.CreateRoots(paths, nameof(paths)));
        }

        public ItemPathScopeBuilder Path(params string[] paths) => query.Path(paths);
        public ItemQueryBuilder WhereAll(Func<IndexedItem, bool> predicate) => query.WhereAll(predicate);
        public ItemQueryBuilder WhereAll(ItemMetadataFilter filter) => query.WhereAll(filter);
        public ItemQueryBuilder WithTraversal(ItemTraversal value) => query.WithTraversal(value);
        public ItemQueryBuilder DistinctItems() => query.DistinctItems();
        public ItemQueryBuilder ThrowOnDuplicateItems() => query.ThrowOnDuplicateItems();
        public ItemQuery Build() => query.Build();

        internal ItemExclusionScopeBuilder AddExclusion(ItemRoot[] roots)
        {
            var pathScope = query.GetScope(scopeIndex);
            var exclusions = pathScope.Exclusions.Concat(new[]
            {
                new ItemExclusionScope { Roots = roots }
            }).ToArray();
            query.SetScope(scopeIndex, Copy(pathScope, exclusions: exclusions));
            return new ItemExclusionScopeBuilder(this, exclusions.Length - 1);
        }

        internal ItemExclusionScope GetExclusion(int index) => query.GetScope(scopeIndex).Exclusions[index];

        internal void SetExclusion(int index, ItemExclusionScope exclusion)
        {
            var scope = query.GetScope(scopeIndex);
            var exclusions = scope.Exclusions.ToArray();
            exclusions[index] = exclusion;
            query.SetScope(scopeIndex, Copy(scope, exclusions: exclusions));
        }

        private ItemPathScopeBuilder WithScope(ItemScope scope)
        {
            var pathScope = query.GetScope(scopeIndex);
            query.SetScope(scopeIndex, new ItemPathScope
            {
                Roots = pathScope.Roots,
                Scope = scope,
                Exclusions = pathScope.Exclusions,
                Filter = pathScope.Filter,
                Predicate = pathScope.Predicate
            });
            return this;
        }

        private static ItemPathScope Copy(
            ItemPathScope source,
            IReadOnlyList<ItemExclusionScope> exclusions = null,
            ItemMetadataFilter filter = null,
            Func<IndexedItem, bool> predicate = null)
        {
            return new ItemPathScope
            {
                Roots = source.Roots,
                Scope = source.Scope,
                Exclusions = exclusions ?? source.Exclusions,
                Filter = filter ?? source.Filter,
                Predicate = predicate ?? source.Predicate
            };
        }

    }

    public sealed class ItemExclusionScopeBuilder
    {
        private readonly ItemPathScopeBuilder pathScope;
        private readonly int exclusionIndex;

        internal ItemExclusionScopeBuilder(ItemPathScopeBuilder pathScope, int exclusionIndex)
        {
            this.pathScope = pathScope;
            this.exclusionIndex = exclusionIndex;
        }

        public ItemExclusionScopeBuilder RootOnly() => WithScope(ItemScope.RootOnly);
        public ItemExclusionScopeBuilder ChildrenOnly() => WithScope(ItemScope.ChildrenOnly);
        public ItemExclusionScopeBuilder DescendantsOnly() => WithScope(ItemScope.DescendantsOnly);
        public ItemExclusionScopeBuilder RootAndChildren() => WithScope(ItemScope.RootAndChildren);
        public ItemExclusionScopeBuilder RootAndDescendants() => WithScope(ItemScope.RootAndDescendants);

        public ItemExclusionScopeBuilder Where(Func<IndexedItem, bool> predicate)
        {
            if (predicate == null)
                throw new ArgumentNullException(nameof(predicate));
            var exclusion = pathScope.GetExclusion(exclusionIndex);
            pathScope.SetExclusion(exclusionIndex, Copy(
                exclusion,
                predicate: ItemQueryBuilder.Combine(exclusion.Predicate, predicate)));
            return this;
        }

        public ItemExclusionScopeBuilder Where(ItemMetadataFilter filter)
        {
            var exclusion = pathScope.GetExclusion(exclusionIndex);
            pathScope.SetExclusion(exclusionIndex, Copy(
                exclusion,
                filter: filter ?? throw new ArgumentNullException(nameof(filter))));
            return this;
        }

        public ItemPathScopeBuilder EndExclusion() => pathScope;
        public ItemExclusionScopeBuilder ExcludePath(params string[] paths) => pathScope.ExcludePath(paths);
        public ItemPathScopeBuilder Path(params string[] paths) => pathScope.Path(paths);
        public ItemQueryBuilder WhereAll(Func<IndexedItem, bool> predicate) => pathScope.WhereAll(predicate);
        public ItemQueryBuilder WhereAll(ItemMetadataFilter filter) => pathScope.WhereAll(filter);
        public ItemQueryBuilder WithTraversal(ItemTraversal value) => pathScope.WithTraversal(value);
        public ItemQueryBuilder DistinctItems() => pathScope.DistinctItems();
        public ItemQueryBuilder ThrowOnDuplicateItems() => pathScope.ThrowOnDuplicateItems();
        public ItemQuery Build() => pathScope.Build();

        private ItemExclusionScopeBuilder WithScope(ItemScope scope)
        {
            var exclusion = pathScope.GetExclusion(exclusionIndex);
            pathScope.SetExclusion(exclusionIndex, new ItemExclusionScope
            {
                Roots = exclusion.Roots,
                Scope = scope,
                Filter = exclusion.Filter,
                Predicate = exclusion.Predicate
            });
            return this;
        }

        private static ItemExclusionScope Copy(
            ItemExclusionScope source,
            ItemMetadataFilter filter = null,
            Func<IndexedItem, bool> predicate = null)
        {
            return new ItemExclusionScope
            {
                Roots = source.Roots,
                Scope = source.Scope,
                Filter = filter ?? source.Filter,
                Predicate = predicate ?? source.Predicate
            };
        }
    }
}
