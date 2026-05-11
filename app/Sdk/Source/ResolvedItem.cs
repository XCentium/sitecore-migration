using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public sealed class ResolvedItem : IItem, IEquatable<ResolvedItem>
    {
        private readonly IItemRepository repository;
        private readonly IPathContext context;
        private readonly ItemData data;
        private readonly bool targetBacked;
        private readonly Func<Guid, CancellationToken, Task<IItemFields>> fieldResolver;

        private ResolvedItem(IItemRepository repository, IPathContext context, ItemData data, bool targetBacked, Func<Guid, CancellationToken, Task<IItemFields>> fieldResolver)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            this.targetBacked = targetBacked;
            this.fieldResolver = fieldResolver;
        }

        public static ResolvedItem FromSourceData(IItemRepository repository, IPathContext context, ItemData data, Func<Guid, CancellationToken, Task<IItemFields>> fieldResolver = null)
        {
            return data == null ? null : new ResolvedItem(repository, context, data, targetBacked: false, fieldResolver);
        }

        public static ResolvedItem FromTargetData(IItemRepository repository, IPathContext context, ItemData data, Func<Guid, CancellationToken, Task<IItemFields>> fieldResolver = null)
        {
            return data == null ? null : new ResolvedItem(repository, context, data, targetBacked: true, fieldResolver);
        }

        public IItemRepository Repository => repository;
        public IPathContext Context => context;
        internal bool TargetBacked => targetBacked;
        public Guid Id => data.Id;
        public Guid ParentId => data.ParentId;
        public Guid TemplateId => data.TemplateId;
        public string Name => data.Name;
        public string Path => data.Path;
        public string FilePath => data.FilePath;
        public string Database => repository.DatabaseName;
        public Task<IItemFields> GetFieldsAsync(CancellationToken cancellationToken = default)
        {
            return GetFieldsCoreAsync(cancellationToken);
        }

        public IItem Parent
        {
            get
            {
                if (ParentId == Guid.Empty)
                    return null;

                var parent = repository.GetById(ParentId);
                return targetBacked ? FromTargetData(repository, context, parent, fieldResolver) : FromSourceData(repository, context, parent, fieldResolver);
            }
        }

        public IReadOnlyList<IItem> Children
        {
            get
            {
                var children = repository.GetChildren(Id);
                return (children ?? Array.Empty<ItemData>())
                    .Select(child => targetBacked ? FromTargetData(repository, context, child, fieldResolver) : FromSourceData(repository, context, child, fieldResolver))
                    .Where(child => child != null)
                    .Cast<IItem>()
                    .ToArray();
            }
        }

        public bool Equals(ResolvedItem other)
        {
            if (ReferenceEquals(null, other))
                return false;

            if (ReferenceEquals(this, other))
                return true;

            return Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ResolvedItem);
        }

        public override int GetHashCode()
        {
            return Id.GetHashCode();
        }

        public static bool operator ==(ResolvedItem left, ResolvedItem right)
        {
            if (ReferenceEquals(left, right))
                return true;

            if (ReferenceEquals(left, null) || ReferenceEquals(right, null))
                return false;

            return left.Equals(right);
        }

        public static bool operator !=(ResolvedItem left, ResolvedItem right)
        {
            return !(left == right);
        }

        public override string ToString()
        {
            return Path;
        }

        private async Task<IItemFields> GetFieldsCoreAsync(CancellationToken cancellationToken)
        {
            if (fieldResolver != null)
                return await fieldResolver(Id, cancellationToken).ConfigureAwait(false);

            return await repository.GetFieldsAsync(Id, context, cancellationToken).ConfigureAwait(false);
        }
    }
}
