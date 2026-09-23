using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Repository
{
    internal sealed class MetadataFilterMatcher
    {
        private readonly HashSet<Guid> includeItemIds;
        private readonly HashSet<Guid> excludeItemIds;
        private readonly HashSet<Guid> includeTemplateIds;
        private readonly HashSet<Guid> excludeTemplateIds;
        private readonly string name;
        private readonly string path;

        internal MetadataFilterMatcher(ItemMetadataFilter filter)
        {
            if (filter == null)
                return;

            includeItemIds = ToSet(filter.IncludeItemIds);
            excludeItemIds = ToSet(filter.ExcludeItemIds);
            includeTemplateIds = ToSet(filter.IncludeTemplateIds);
            excludeTemplateIds = ToSet(filter.ExcludeTemplateIds);
            name = filter.NameEquals;
            path = filter.PathEquals == null
                ? null
                : RepositoryPath.Normalize(filter.PathEquals, nameof(filter.PathEquals));
        }

        internal bool Matches(IndexedItem item)
        {
            if (includeItemIds != null && !includeItemIds.Contains(item.Id))
                return false;
            if (excludeItemIds != null && excludeItemIds.Contains(item.Id))
                return false;
            if (includeTemplateIds != null && !includeTemplateIds.Contains(item.TemplateId))
                return false;
            if (excludeTemplateIds != null && excludeTemplateIds.Contains(item.TemplateId))
                return false;
            if (name != null && !string.Equals(name, item.Name, StringComparison.OrdinalIgnoreCase))
                return false;
            if (path != null && !RepositoryPath.Comparer.Equals(path, item.Path))
                return false;

            return true;
        }

        private static HashSet<Guid> ToSet(IReadOnlyCollection<Guid> values)
        {
            return values == null ? null : new HashSet<Guid>(values);
        }
    }
}
