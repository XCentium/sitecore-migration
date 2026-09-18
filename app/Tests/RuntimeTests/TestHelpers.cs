using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    internal sealed class FakeItemRepository : IIndexableItemRepository
    {
        private readonly Dictionary<Guid, ItemData> items = new Dictionary<Guid, ItemData>();
        private readonly Dictionary<string, ItemData> itemsByPath = new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Guid, List<ItemData>> children = new Dictionary<Guid, List<ItemData>>();
        private readonly Dictionary<Guid, ItemFieldSnapshot> fields = new Dictionary<Guid, ItemFieldSnapshot>();
        private readonly Dictionary<string, string> blobValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Guid> finalStates = new HashSet<Guid>();

        public FakeItemRepository(string databaseName)
        {
            DatabaseName = databaseName;
        }

        public string DatabaseName { get; }

        public int ItemCount => items.Count;

        public int GetByIdCalls { get; private set; }

        public int GetByIdAsyncCalls { get; private set; }

        public int GetByPathCalls { get; private set; }

        public int GetByPathAsyncCalls { get; private set; }

        public int GetChildrenCalls { get; private set; }

        public int GetChildrenAsyncCalls { get; private set; }

        public int GetFieldsAsyncCalls { get; private set; }

        public int GetBlobValueAsyncCalls { get; private set; }

        public int SaveIndexAsyncCalls { get; private set; }

        public FakeItemRepository AddItem(ItemData item, FieldContainer fieldContainer = null)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            items[item.Id] = item;
            itemsByPath[item.Path] = item;

            if (item.ParentId != Guid.Empty)
            {
                if (!children.TryGetValue(item.ParentId, out var list))
                {
                    list = new List<ItemData>();
                    children[item.ParentId] = list;
                }

                list.Add(item);
            }

            if (fieldContainer != null)
                fields[item.Id] = ItemFieldSnapshot.FromContainer(fieldContainer);

            return this;
        }

        public FakeItemRepository AddBlobValue(Guid itemId, string blobValue, string language = null, string version = null)
        {
            blobValues[BuildBlobKey(itemId, language, version)] = blobValue;
            return this;
        }

        public FakeItemRepository MarkFinalState(Guid stateId)
        {
            if (stateId != Guid.Empty)
                finalStates.Add(stateId);

            return this;
        }

        public ItemData GetById(Guid id)
        {
            GetByIdCalls++;
            items.TryGetValue(id, out var item);
            return item;
        }

        public IReadOnlyList<ItemData> GetChildren(Guid parentId)
        {
            GetChildrenCalls++;
            return TryGetChildren(parentId);
        }

        public ItemData GetByPath(string path)
        {
            GetByPathCalls++;
            return TryGetItem(path);
        }

        public Task<ItemData> GetByIdAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetByIdAsyncCalls++;
            return Task.FromResult(TryGetItem(id));
        }

        public Task<ItemData> GetByPathAsync(string path, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetByPathAsyncCalls++;
            return Task.FromResult(TryGetItem(path));
        }

        public Task<IReadOnlyList<ItemData>> GetChildrenAsync(Guid parentId, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetChildrenAsyncCalls++;
            return Task.FromResult(TryGetChildren(parentId));
        }

        public Task<IReadOnlyList<ItemData>> EnumerateScopeAsync(string rootPath, ScopeKind scope, IPathContext executionContext, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ItemData>>(Array.Empty<ItemData>());
        }

        public Task<ItemFieldSnapshot> GetFieldsAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default)
        {
            GetFieldsAsyncCalls++;
            return Task.FromResult(fields.TryGetValue(id, out var snapshot) ? snapshot : ItemFieldSnapshot.Empty);
        }

        public Task<string> GetBlobValueAsync(Guid id, IPathContext context, string language = null, string version = null, CancellationToken cancellationToken = default)
        {
            GetBlobValueAsyncCalls++;
            blobValues.TryGetValue(BuildBlobKey(id, language, version), out var blob);
            return Task.FromResult(blob);
        }

        public Task<string> GetTemplateNameAsync(Guid templateId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string>(null);
        }

        public Task<string> SaveIndexAsync(string indexFilePath, CancellationToken cancellationToken = default)
        {
            SaveIndexAsyncCalls++;

            if (!string.IsNullOrWhiteSpace(indexFilePath))
                File.WriteAllText(indexFilePath, $"{ItemCount}");

            return Task.FromResult(indexFilePath);
        }

        public bool TryGetFinalState(Guid stateId, out bool isFinal)
        {
            isFinal = finalStates.Contains(stateId);
            return finalStates.Contains(stateId);
        }

        private ItemData TryGetItem(Guid id)
        {
            items.TryGetValue(id, out var item);
            return item;
        }

        private ItemData TryGetItem(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            itemsByPath.TryGetValue(path, out var item);
            return item;
        }

        private IReadOnlyList<ItemData> TryGetChildren(Guid parentId)
        {
            return children.TryGetValue(parentId, out var list) ? list.ToArray() : Array.Empty<ItemData>();
        }

        private static string BuildBlobKey(Guid id, string language, string version)
        {
            return $"{id:B}:{language ?? string.Empty}:{version ?? string.Empty}";
        }
    }

    internal sealed class TestPathContext : IPathContext
    {
        public IItem SourceItem { get; set; }
        public IItem TargetItem { get; set; }
        public IItem RootItem { get; set; }
        public string RootPath { get; set; } = string.Empty;
        public Guid? RootId { get; set; }
        public bool IncludeRoot { get; set; }
        public bool IncludeChildren { get; set; }
        public bool IncludeDescendants { get; set; }
        public bool EnableFieldCache { get; set; }
        public string Path { get; set; } = string.Empty;
    }
}
