using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Source;
using V3ItemRepository = Nevnet.Sitecore.Migration.Sdk.IItemRepository;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Repository
{
    internal sealed class RuntimeItemContext : IItemContext
    {
        internal RuntimeItemContext(
            IndexedItem item,
            IndexedItem rootItem,
            RuntimeItemRepository repository,
            int scopeIndex,
            int pathIndex,
            long sequence)
        {
            Item = item;
            RootItem = rootItem;
            Repository = repository;
            ScopeIndex = scopeIndex;
            PathIndex = pathIndex;
            Sequence = sequence;
        }

        public IndexedItem Item { get; }
        public IndexedItem RootItem { get; }
        public V3ItemRepository Repository { get; }
        public int ScopeIndex { get; }
        public int PathIndex { get; }
        public long Sequence { get; }

        public ValueTask<IItemFields> GetFieldsAsync(
            FieldReadOptions options = null,
            CancellationToken cancellationToken = default)
        {
            return Repository.GetFieldsAsync(Item.Id, options, cancellationToken);
        }

        public ValueTask<string> GetBlobValueAsync(
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default)
        {
            return Repository.GetBlobValueAsync(Item.Id, language, version, cancellationToken);
        }
    }
}
