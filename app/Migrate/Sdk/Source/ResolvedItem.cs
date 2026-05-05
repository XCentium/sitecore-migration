using System;
using System.Collections.Generic;
using System.Linq;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public sealed class ResolvedItem : IItem, IEquatable<ResolvedItem>
    {
        private readonly IItemRepository repository;
        private readonly IPathContext context;
        private readonly ItemData data;
        private readonly bool targetBacked;

        private ResolvedItem(IItemRepository repository, IPathContext context, ItemData data, bool targetBacked)
        {
            this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            this.targetBacked = targetBacked;
        }

        public static ResolvedItem FromSourceData(IItemRepository repository, IPathContext context, ItemData data)
        {
            return data == null ? null : new ResolvedItem(repository, context, data, targetBacked: false);
        }

        public static ResolvedItem FromTargetData(IItemRepository repository, IPathContext context, ItemData data)
        {
            return data == null ? null : new ResolvedItem(repository, context, data, targetBacked: true);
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
        public FieldContainer Fields => ItemExtensions.GetFieldsAsync(this, fieldNames: null, renameFields: null).GetAwaiter().GetResult();

        public IItem Parent
        {
            get
            {
                if (ParentId == Guid.Empty)
                    return null;

                var parent = repository.GetByIdAsync(ParentId, context).GetAwaiter().GetResult();
                return targetBacked ? FromTargetData(repository, context, parent) : FromSourceData(repository, context, parent);
            }
        }

        public IReadOnlyList<IItem> Children
        {
            get
            {
                var children = repository.GetChildrenAsync(Id, context).GetAwaiter().GetResult();
                return (children ?? Array.Empty<ItemData>())
                    .Select(child => targetBacked ? FromTargetData(repository, context, child) : FromSourceData(repository, context, child))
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
    }
}
