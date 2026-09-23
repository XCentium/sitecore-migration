using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using ProtoBuf;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Indexing
{
    public sealed class RepositoryIndexInspection
    {
        internal RepositoryIndexInspection(
            int schemaVersion,
            int expectedSchemaVersion,
            string providerName,
            string providerFormatVersion,
            string corpusIdentity,
            string repositoryAlias,
            DateTime createdUtc,
            int itemCount,
            string provenance,
            string validationMode,
            IReadOnlyList<string> locatorTypes)
        {
            SchemaVersion = schemaVersion;
            ExpectedSchemaVersion = expectedSchemaVersion;
            ProviderName = providerName;
            ProviderFormatVersion = providerFormatVersion;
            CorpusIdentity = corpusIdentity;
            RepositoryAlias = repositoryAlias;
            CreatedUtc = createdUtc;
            ItemCount = itemCount;
            Provenance = provenance;
            ValidationMode = validationMode;
            LocatorTypes = locatorTypes;
        }

        public int SchemaVersion { get; }
        public int ExpectedSchemaVersion { get; }
        public bool Compatible => SchemaVersion == ExpectedSchemaVersion;
        public string ProviderName { get; }
        public string ProviderFormatVersion { get; }
        public string CorpusIdentity { get; }
        public string RepositoryAlias { get; }
        public DateTime CreatedUtc { get; }
        public int ItemCount { get; }
        public string Provenance { get; }
        public string ValidationMode { get; }
        public IReadOnlyList<string> LocatorTypes { get; }
    }

    public sealed class RepositoryIndexStore
    {
        private const int CurrentSchemaVersion = 1;

        public async Task SaveAsync(
            string path,
            RepositoryIndexSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("An index output path is required.", nameof(path));
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));

            var fullPath = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var model = PersistedIndex.FromSnapshot(snapshot);
                using (var memory = new MemoryStream())
                {
                    Serializer.Serialize(memory, model);
                    var bytes = memory.ToArray();
                    using (var stream = new FileStream(
                        temporaryPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        useAsync: true))
                    {
                        await stream.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
                        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }
                }

                ReplaceAtomically(temporaryPath, fullPath);
            }
            catch
            {
                TryDelete(temporaryPath);
                throw;
            }
        }

        public async Task<RepositoryIndexSnapshot> LoadAsync(
            string path,
            CancellationToken cancellationToken = default)
        {
            var result = await ReadAsync(path, cancellationToken).ConfigureAwait(false);
            var fullPath = result.path;
            var model = result.model;
            return model.ToSnapshot(fullPath);
        }

        public async Task<RepositoryIndexInspection> InspectAsync(
            string path,
            CancellationToken cancellationToken = default)
        {
            var result = await ReadAsync(path, cancellationToken).ConfigureAwait(false);
            return result.model.ToInspection();
        }

        private static async Task<(string path, PersistedIndex model)> ReadAsync(
            string path,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("An index path is required.", nameof(path));

            var fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("The repository index was not found.", fullPath);

            byte[] bytes;
            using (var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            {
                if (stream.Length > int.MaxValue)
                    throw new RepositoryFormatException($"Repository index '{fullPath}' is too large to load.");
                bytes = new byte[(int)stream.Length];
                var offset = 0;
                while (offset < bytes.Length)
                {
                    var read = await stream.ReadAsync(bytes, offset, bytes.Length - offset, cancellationToken).ConfigureAwait(false);
                    if (read == 0)
                        throw new EndOfStreamException($"Repository index '{fullPath}' ended unexpectedly.");
                    offset += read;
                }
            }

            try
            {
                using (var memory = new MemoryStream(bytes, writable: false))
                    return (fullPath, Serializer.Deserialize<PersistedIndex>(memory));
            }
            catch (Exception exception)
            {
                throw new RepositoryFormatException($"Repository index '{fullPath}' is invalid.", exception);
            }
        }

        private static void ReplaceAtomically(string temporaryPath, string finalPath)
        {
            if (!File.Exists(finalPath))
            {
                File.Move(temporaryPath, finalPath);
                return;
            }

            var backupPath = finalPath + "." + Guid.NewGuid().ToString("N") + ".bak";
            try
            {
                File.Replace(temporaryPath, finalPath, backupPath, ignoreMetadataErrors: true);
            }
            finally
            {
                TryDelete(backupPath);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        [ProtoContract]
        private sealed class PersistedIndex
        {
            [ProtoMember(1)] public int SchemaVersion { get; set; }
            [ProtoMember(2)] public string ProviderName { get; set; }
            [ProtoMember(3)] public string ProviderFormatVersion { get; set; }
            [ProtoMember(4)] public string CorpusIdentity { get; set; }
            [ProtoMember(5)] public string RepositoryAlias { get; set; }
            [ProtoMember(6)] public long CreatedUtcTicks { get; set; }
            [ProtoMember(7)] public string Provenance { get; set; }
            [ProtoMember(8)] public string ValidationMode { get; set; }
            [ProtoMember(9)] public List<PersistedRecord> Records { get; set; } = new List<PersistedRecord>();

            public static PersistedIndex FromSnapshot(RepositoryIndexSnapshot snapshot)
            {
                return new PersistedIndex
                {
                    SchemaVersion = CurrentSchemaVersion,
                    ProviderName = Require(snapshot.ProviderName, nameof(snapshot.ProviderName)),
                    ProviderFormatVersion = snapshot.ProviderFormatVersion ?? string.Empty,
                    CorpusIdentity = Require(snapshot.CorpusIdentity, nameof(snapshot.CorpusIdentity)),
                    RepositoryAlias = Require(snapshot.RepositoryAlias, nameof(snapshot.RepositoryAlias)),
                    CreatedUtcTicks = (snapshot.CreatedUtc == default ? DateTime.UtcNow : snapshot.CreatedUtc).ToUniversalTime().Ticks,
                    Provenance = snapshot.Provenance ?? string.Empty,
                    ValidationMode = snapshot.ValidationMode ?? string.Empty,
                    Records = (snapshot.Records ?? throw new ArgumentException("Index records are required.", nameof(snapshot)))
                        .Select(PersistedRecord.FromRecord)
                        .ToList()
                };
            }

            public RepositoryIndexSnapshot ToSnapshot(string path)
            {
                if (SchemaVersion != CurrentSchemaVersion)
                    throw new RepositoryFormatException($"Repository index '{path}' uses schema {SchemaVersion}; expected {CurrentSchemaVersion}.");

                return new RepositoryIndexSnapshot
                {
                    SchemaVersion = SchemaVersion,
                    ProviderName = Require(ProviderName, nameof(ProviderName)),
                    ProviderFormatVersion = ProviderFormatVersion ?? string.Empty,
                    CorpusIdentity = Require(CorpusIdentity, nameof(CorpusIdentity)),
                    RepositoryAlias = Require(RepositoryAlias, nameof(RepositoryAlias)),
                    CreatedUtc = new DateTime(CreatedUtcTicks, DateTimeKind.Utc),
                    Provenance = Provenance ?? string.Empty,
                    ValidationMode = ValidationMode ?? string.Empty,
                    Records = (Records ?? new List<PersistedRecord>()).Select(record => record.ToRecord()).ToArray()
                };
            }

            public RepositoryIndexInspection ToInspection()
            {
                DateTime createdUtc;
                try
                {
                    createdUtc = new DateTime(CreatedUtcTicks, DateTimeKind.Utc);
                }
                catch (ArgumentOutOfRangeException)
                {
                    createdUtc = default;
                }

                return new RepositoryIndexInspection(
                    SchemaVersion,
                    CurrentSchemaVersion,
                    ProviderName ?? string.Empty,
                    ProviderFormatVersion ?? string.Empty,
                    CorpusIdentity ?? string.Empty,
                    RepositoryAlias ?? string.Empty,
                    createdUtc,
                    Records?.Count ?? 0,
                    Provenance ?? string.Empty,
                    ValidationMode ?? string.Empty,
                    (Records ?? new List<PersistedRecord>())
                        .Select(record => record?.LocatorType ?? string.Empty)
                        .Where(value => value.Length > 0)
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(value => value, StringComparer.Ordinal)
                        .ToArray());
            }
        }

        [ProtoContract]
        private sealed class PersistedRecord
        {
            [ProtoMember(1)] public string Id { get; set; }
            [ProtoMember(2)] public string ParentId { get; set; }
            [ProtoMember(3)] public string TemplateId { get; set; }
            [ProtoMember(4)] public string Name { get; set; }
            [ProtoMember(5)] public string Path { get; set; }
            [ProtoMember(6)] public string LocatorType { get; set; }
            [ProtoMember(7)] public string LocatorValue { get; set; }

            public static PersistedRecord FromRecord(ProviderIndexRecord record)
            {
                if (record == null)
                    throw new ArgumentException("Index records cannot contain null values.", nameof(record));
                return new PersistedRecord
                {
                    Id = record.Id.ToString("D"),
                    ParentId = record.ParentId.ToString("D"),
                    TemplateId = record.TemplateId.ToString("D"),
                    Name = record.Name,
                    Path = record.Path,
                    LocatorType = record.Locator.Type,
                    LocatorValue = record.Locator.Value
                };
            }

            public ProviderIndexRecord ToRecord()
            {
                try
                {
                    return new ProviderIndexRecord(
                        Guid.Parse(Id),
                        Guid.Parse(ParentId),
                        Guid.Parse(TemplateId),
                        Require(Name, nameof(Name)),
                        Require(Path, nameof(Path)),
                        new ProviderItemLocator(
                            Require(LocatorType, nameof(LocatorType)),
                            Require(LocatorValue, nameof(LocatorValue))));
                }
                catch (Exception exception) when (!(exception is RepositoryFormatException))
                {
                    throw new RepositoryFormatException("The persisted repository index contains an invalid record.", exception);
                }
            }
        }

        private static string Require(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new RepositoryFormatException($"The persisted repository index is missing '{name}'.");
            return value;
        }
    }
}
