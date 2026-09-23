using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Nevnet.Sitecore.Migration.Sdk
{
    public static class ItemQueryJson
    {
        public static string Serialize(ItemQuery query, JsonSerializerOptions options = null)
        {
            if (query == null)
                throw new ArgumentNullException(nameof(query));
            if (query.Predicate != null || ContainsRuntimePredicates(query))
            {
                throw new InvalidOperationException(
                    "Queries containing runtime predicates cannot be serialized. Use structured ItemMetadataFilter values instead.");
            }

            return JsonSerializer.Serialize(QueryModel.FromQuery(query), options);
        }

        public static ItemQuery Deserialize(string json, JsonSerializerOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Query JSON is required.", nameof(json));
            var model = JsonSerializer.Deserialize<QueryModel>(json, options)
                ?? throw new InvalidOperationException("Query JSON did not contain a query object.");
            return model.ToQuery();
        }

        private sealed class QueryModel
        {
            public List<PathScopeModel> Scopes { get; set; } = new List<PathScopeModel>();
            public ItemMetadataFilter Filter { get; set; }
            public DuplicateItemHandling DuplicateHandling { get; set; }
            public ItemTraversal Traversal { get; set; }

            public static QueryModel FromQuery(ItemQuery query)
            {
                return new QueryModel
                {
                    Scopes = (query.Scopes ?? Array.Empty<ItemPathScope>()).Select(PathScopeModel.FromScope).ToList(),
                    Filter = query.Filter,
                    DuplicateHandling = query.DuplicateHandling,
                    Traversal = query.Traversal
                };
            }

            public ItemQuery ToQuery()
            {
                return new ItemQuery
                {
                    Scopes = (Scopes ?? new List<PathScopeModel>()).Select(scope => scope.ToScope()).ToArray(),
                    Filter = Filter,
                    DuplicateHandling = DuplicateHandling,
                    Traversal = Traversal
                };
            }
        }

        private sealed class PathScopeModel
        {
            public List<RootModel> Roots { get; set; } = new List<RootModel>();
            public ItemScope Scope { get; set; } = ItemScope.RootAndDescendants;
            public List<ExclusionScopeModel> Exclusions { get; set; } = new List<ExclusionScopeModel>();
            public ItemMetadataFilter Filter { get; set; }

            public static PathScopeModel FromScope(ItemPathScope scope)
            {
                if (scope == null)
                    throw new InvalidOperationException("Queries cannot contain null path scopes.");
                return new PathScopeModel
                {
                    Roots = (scope.Roots ?? Array.Empty<ItemRoot>()).Select(RootModel.FromRoot).ToList(),
                    Scope = scope.Scope,
                    Exclusions = (scope.Exclusions ?? Array.Empty<ItemExclusionScope>()).Select(ExclusionScopeModel.FromScope).ToList(),
                    Filter = scope.Filter
                };
            }

            public ItemPathScope ToScope()
            {
                return new ItemPathScope
                {
                    Roots = (Roots ?? new List<RootModel>()).Select(root => root.ToRoot()).ToArray(),
                    Scope = Scope,
                    Exclusions = (Exclusions ?? new List<ExclusionScopeModel>()).Select(exclusion => exclusion.ToScope()).ToArray(),
                    Filter = Filter
                };
            }
        }

        private sealed class ExclusionScopeModel
        {
            public List<RootModel> Roots { get; set; } = new List<RootModel>();
            public ItemScope Scope { get; set; } = ItemScope.RootAndDescendants;
            public ItemMetadataFilter Filter { get; set; }

            public static ExclusionScopeModel FromScope(ItemExclusionScope scope)
            {
                if (scope == null)
                    throw new InvalidOperationException("Path scopes cannot contain null exclusion scopes.");
                return new ExclusionScopeModel
                {
                    Roots = (scope.Roots ?? Array.Empty<ItemRoot>()).Select(RootModel.FromRoot).ToList(),
                    Scope = scope.Scope,
                    Filter = scope.Filter
                };
            }

            public ItemExclusionScope ToScope()
            {
                return new ItemExclusionScope
                {
                    Roots = (Roots ?? new List<RootModel>()).Select(root => root.ToRoot()).ToArray(),
                    Scope = Scope,
                    Filter = Filter
                };
            }
        }

        private sealed class RootModel
        {
            public Guid? Id { get; set; }
            public string Path { get; set; }

            public static RootModel FromRoot(ItemRoot root)
            {
                if (root == null)
                    throw new InvalidOperationException("A query root is required.");
                return new RootModel { Id = root.Id, Path = root.Path };
            }

            public ItemRoot ToRoot()
            {
                if (Id.HasValue)
                    return ItemRoot.FromId(Id.Value);
                return ItemRoot.FromPath(Path);
            }
        }

        private static bool ContainsRuntimePredicates(ItemQuery query)
        {
            return (query.Scopes ?? Array.Empty<ItemPathScope>()).Any(scope =>
                scope?.Predicate != null ||
                (scope?.Exclusions ?? Array.Empty<ItemExclusionScope>()).Any(exclusion => exclusion?.Predicate != null));
        }
    }
}
