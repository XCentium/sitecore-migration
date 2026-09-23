using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Sdk
{
    public interface IRepositoryProvider
    {
        string Name { get; }

        Task<IOpenRepositorySource> OpenAsync(
            RepositoryOpenRequest request,
            CancellationToken cancellationToken = default);
    }

    public interface IOpenRepositorySource : IAsyncDisposable
    {
        RepositoryIdentity Identity { get; }
        RepositoryCapabilities Capabilities { get; }
        IReadOnlyList<ProviderIndexRecord> IndexRecords { get; }

        ValueTask<IItemFields> LoadFieldsAsync(
            ProviderItemLocator locator,
            CancellationToken cancellationToken = default);

        ValueTask<string> LoadBlobValueAsync(
            ProviderItemLocator locator,
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default);
    }

    public interface IProviderDiagnostics
    {
        ProviderDiagnosticsSnapshot GetProviderDiagnostics();
    }

    public sealed class ProviderDiagnosticsSnapshot
    {
        public static ProviderDiagnosticsSnapshot Empty { get; } = new ProviderDiagnosticsSnapshot();

        public ProviderDiagnosticsSnapshot(
            long requestCount = 0,
            long retryCount = 0,
            long throttleCount = 0,
            long timeoutCount = 0,
            long cancellationCount = 0,
            long upstreamEnumerationCount = 0,
            int activeRequests = 0,
            int peakConcurrentRequests = 0)
        {
            RequestCount = requestCount;
            RetryCount = retryCount;
            ThrottleCount = throttleCount;
            TimeoutCount = timeoutCount;
            CancellationCount = cancellationCount;
            UpstreamEnumerationCount = upstreamEnumerationCount;
            ActiveRequests = activeRequests;
            PeakConcurrentRequests = peakConcurrentRequests;
        }

        public long RequestCount { get; }
        public long RetryCount { get; }
        public long ThrottleCount { get; }
        public long TimeoutCount { get; }
        public long CancellationCount { get; }
        public long UpstreamEnumerationCount { get; }
        public int ActiveRequests { get; }
        public int PeakConcurrentRequests { get; }
    }

    public interface IItemRepository
    {
        string Alias { get; }
        RepositoryIdentity Identity { get; }
        int ItemCount { get; }

        IndexedItem FindById(Guid id);
        IndexedItem FindByPath(string path);
        ItemQueryResult ExecuteQuery(ItemQuery query);

        ValueTask<IItemFields> GetFieldsAsync(
            Guid itemId,
            FieldReadOptions options = null,
            CancellationToken cancellationToken = default);

        ValueTask<string> GetBlobValueAsync(
            Guid itemId,
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default);
    }

    public interface IItemContext
    {
        IndexedItem Item { get; }
        IndexedItem RootItem { get; }
        IItemRepository Repository { get; }
        int ScopeIndex { get; }
        int PathIndex { get; }
        long Sequence { get; }

        ValueTask<IItemFields> GetFieldsAsync(
            FieldReadOptions options = null,
            CancellationToken cancellationToken = default);

        ValueTask<string> GetBlobValueAsync(
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default);
    }

    public sealed class ItemQueryResult : IReadOnlyList<IItemContext>
    {
        private readonly IItemContext[] items;

        internal ItemQueryResult(
            ItemQuery query,
            IItemRepository repository,
            IEnumerable<IItemContext> items)
        {
            Query = query ?? throw new ArgumentNullException(nameof(query));
            Repository = repository ?? throw new ArgumentNullException(nameof(repository));
            this.items = items?.ToArray() ?? throw new ArgumentNullException(nameof(items));
        }

        public ItemQuery Query { get; }
        public IItemRepository Repository { get; }
        public int Count => items.Length;
        public IItemContext this[int index] => items[index];

        public IEnumerator<IItemContext> GetEnumerator() => ((IEnumerable<IItemContext>)items).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
    }

    public sealed class RepositoryOpenRequest
    {
        public string Alias { get; set; }
        public string Source { get; set; }
        public RepositoryIndexSnapshot PersistedIndex { get; set; }
        public IReadOnlyDictionary<string, string> ProviderOptions { get; set; }
    }

    public sealed class RepositoryIdentity
    {
        public RepositoryIdentity(string providerName, string corpusIdentity, string providerFormatVersion)
        {
            if (string.IsNullOrWhiteSpace(providerName))
                throw new ArgumentException("A provider name is required.", nameof(providerName));
            if (string.IsNullOrWhiteSpace(corpusIdentity))
                throw new ArgumentException("A corpus identity is required.", nameof(corpusIdentity));

            ProviderName = providerName.Trim();
            CorpusIdentity = corpusIdentity.Trim();
            ProviderFormatVersion = providerFormatVersion?.Trim() ?? string.Empty;
        }

        public string ProviderName { get; }
        public string CorpusIdentity { get; }
        public string ProviderFormatVersion { get; }
    }

    public sealed class RepositoryCapabilities
    {
        public static RepositoryCapabilities Default => new RepositoryCapabilities();

        public bool FieldsResident { get; set; }
        public bool BlobValuesResident { get; set; }
        public bool RefreshMayContactUpstream { get; set; } = true;
    }

    public sealed class ProviderItemLocator : IEquatable<ProviderItemLocator>
    {
        public ProviderItemLocator(string type, string value)
        {
            if (string.IsNullOrWhiteSpace(type))
                throw new ArgumentException("A provider locator type is required.", nameof(type));
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("A provider locator value is required.", nameof(value));

            Type = type.Trim();
            Value = value.Trim();
        }

        public string Type { get; }
        public string Value { get; }

        public bool Equals(ProviderItemLocator other)
        {
            return other != null
                && string.Equals(Type, other.Type, StringComparison.Ordinal)
                && string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) => Equals(obj as ProviderItemLocator);
        public override int GetHashCode() => unchecked((Type.GetHashCode() * 397) ^ Value.GetHashCode());
        public override string ToString() => $"{Type}:{Value}";
    }

    public sealed class ProviderIndexRecord
    {
        public ProviderIndexRecord(
            Guid id,
            Guid parentId,
            Guid templateId,
            string name,
            string path,
            ProviderItemLocator locator)
        {
            if (id == Guid.Empty)
                throw new ArgumentException("An item ID is required.", nameof(id));
            if (templateId == Guid.Empty)
                throw new ArgumentException("A template ID is required.", nameof(templateId));
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An item name is required.", nameof(name));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("An item path is required.", nameof(path));

            Id = id;
            ParentId = parentId;
            TemplateId = templateId;
            Name = name;
            Path = path;
            Locator = locator ?? throw new ArgumentNullException(nameof(locator));
        }

        public Guid Id { get; }
        public Guid ParentId { get; }
        public Guid TemplateId { get; }
        public string Name { get; }
        public string Path { get; }
        public ProviderItemLocator Locator { get; }
    }

    public sealed class RepositoryIndexSnapshot
    {
        public int SchemaVersion { get; set; }
        public string ProviderName { get; set; }
        public string ProviderFormatVersion { get; set; }
        public string CorpusIdentity { get; set; }
        public string RepositoryAlias { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string Provenance { get; set; }
        public string ValidationMode { get; set; }
        public IReadOnlyList<ProviderIndexRecord> Records { get; set; }
    }

    public enum FieldCacheBehavior
    {
        Default,
        Bypass,
        Refresh
    }

    public sealed class FieldReadOptions
    {
        private FieldReadOptions(FieldCacheBehavior cacheBehavior)
        {
            CacheBehavior = cacheBehavior;
        }

        public static FieldReadOptions Default { get; } = new FieldReadOptions(FieldCacheBehavior.Default);
        public static FieldReadOptions BypassCache { get; } = new FieldReadOptions(FieldCacheBehavior.Bypass);
        public static FieldReadOptions RefreshCache { get; } = new FieldReadOptions(FieldCacheBehavior.Refresh);

        public FieldCacheBehavior CacheBehavior { get; }
    }

    public class RepositoryFormatException : Exception
    {
        public RepositoryFormatException(string message)
            : base(message)
        {
        }

        public RepositoryFormatException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
