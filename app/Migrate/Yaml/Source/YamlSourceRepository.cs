using ProtoBuf;
using Nevnet.Sitecore.Migration.Source;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Yaml.Source
{
    public sealed class YamlSourceRepository : IIndexableSourceRepository
    {
        private static readonly Guid TemplateTemplateId = Guid.Parse("ab86861a-6030-46c5-b394-e8f99e8b87db");
        private readonly YamlSourceParser parser = new YamlSourceParser();
        private readonly Dictionary<Guid, IndexedSourceItem> byId = new Dictionary<Guid, IndexedSourceItem>();
        private readonly Dictionary<string, Guid> byPath = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Guid, List<Guid>> childrenByParentId = new Dictionary<Guid, List<Guid>>();
        private readonly Dictionary<Guid, string> templateNamesById = new Dictionary<Guid, string>();
        private readonly Dictionary<Guid, bool> workflowStateFinalById = new Dictionary<Guid, bool>();
        private readonly ConcurrentDictionary<Guid, Lazy<Task<string>>> fieldTypeNamesByFieldId = new ConcurrentDictionary<Guid, Lazy<Task<string>>>();
        private readonly FieldNormalizationSettings normalizationSettings;

        private YamlSourceRepository(string databaseName, string corpusRootPath, FieldNormalizationSettings normalizationSettings)
        {
            DatabaseName = databaseName ?? string.Empty;
            CorpusRootPath = corpusRootPath ?? string.Empty;
            IndexFilePath = string.Empty;
            this.normalizationSettings = normalizationSettings ?? FieldNormalizationSettings.Empty;
            SeedFieldTypeCache(this.normalizationSettings);
            Files = Directory.GetFiles(CorpusRootPath, "*.yml", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(CorpusRootPath, "*.yaml", SearchOption.AllDirectories))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private YamlSourceRepository(string databaseName, string corpusRootPath, string indexFilePath, IEnumerable<SourceIndexRecord> records, FieldNormalizationSettings normalizationSettings)
        {
            DatabaseName = databaseName ?? string.Empty;
            CorpusRootPath = corpusRootPath ?? string.Empty;
            IndexFilePath = indexFilePath ?? string.Empty;
            this.normalizationSettings = normalizationSettings ?? FieldNormalizationSettings.Empty;
            SeedFieldTypeCache(this.normalizationSettings);
            Files = (records ?? Enumerable.Empty<SourceIndexRecord>())
                .Select(record => record.FilePath)
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            IndexRecords(records);
        }

        public string DatabaseName { get; }
        public string CorpusRootPath { get; }
        public string IndexFilePath { get; }
        public string[] Files { get; }
        public int ItemCount => byId.Count;

        public static async Task<YamlSourceRepository> CreateAsync(string rootPath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default)
        {
            return await CreateAsync(rootPath, normalizationSettings, progress: null, cancellationToken).ConfigureAwait(false);
        }

        internal static async Task<YamlSourceRepository> CreateAsync(string rootPath, FieldNormalizationSettings normalizationSettings, Action<int, int> progress, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rootPath))
                throw new ArgumentException("A source YAML root path is required.", nameof(rootPath));

            var repository = CreateFileSystemRepository(rootPath, normalizationSettings);
            await repository.IndexFilesAsync(repository.Files, progress, cancellationToken).ConfigureAwait(false);

            return repository;
        }

        public static async Task<YamlSourceRepository> FromIndexAsync(string indexFilePath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(indexFilePath))
                throw new ArgumentException("An index file path is required.", nameof(indexFilePath));

            var normalizedIndexPath = NormalizePath(indexFilePath);
            if (!File.Exists(normalizedIndexPath))
                throw new FileNotFoundException($"Source index file not found: {normalizedIndexPath}");

            var buffer = await ReadAllBytesAsync(normalizedIndexPath, cancellationToken).ConfigureAwait(false);
            using var stream = new MemoryStream(buffer, writable: false);
            var header = Serializer.DeserializeWithLengthPrefix<SourceIndexHeader>(stream, PrefixStyle.Base128);
            if (header == null)
                throw new InvalidDataException("The source index file is empty.");

            if (header.SchemaVersion != SourceIndexHeader.CurrentSchemaVersion)
                throw new InvalidDataException($"Unsupported source index schema version: {header.SchemaVersion}");

            var records = new List<SourceIndexRecord>();
            while (true)
            {
                var record = Serializer.DeserializeWithLengthPrefix<SourceIndexRecord>(stream, PrefixStyle.Base128);
                if (record == null)
                    break;

                records.Add(record);
            }

            var workflowStates = new List<SourceIndexWorkflowState>();
            while (true)
            {
                var workflowState = Serializer.DeserializeWithLengthPrefix<SourceIndexWorkflowState>(stream, PrefixStyle.Base128);
                if (workflowState == null)
                    break;

                workflowStates.Add(workflowState);
            }

            var repository = new YamlSourceRepository(header.DatabaseName, header.CorpusRootPath, normalizedIndexPath, records, normalizationSettings);
            repository.IndexWorkflowStates(workflowStates);
            return repository;
        }

        public async Task<string> SaveIndexAsync(string indexFilePath, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(indexFilePath))
                throw new ArgumentException("An index file path is required.", nameof(indexFilePath));

            var normalizedIndexPath = NormalizePath(indexFilePath);
            var directory = Path.GetDirectoryName(normalizedIndexPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            using (var stream = new MemoryStream())
            {
                Serializer.SerializeWithLengthPrefix(stream, new SourceIndexHeader
                {
                    DatabaseName = DatabaseName,
                    CorpusRootPath = CorpusRootPath,
                    CreatedUtc = DateTime.UtcNow
                }, PrefixStyle.Base128);

                foreach (var record in byId.Values.OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase))
                {
                    Serializer.SerializeWithLengthPrefix(stream, new SourceIndexRecord
                    {
                        Id = record.Id,
                        ParentId = record.ParentId,
                        TemplateId = record.TemplateId,
                        Name = record.Name,
                        Path = record.Path,
                        FilePath = record.FilePath
                    }, PrefixStyle.Base128);
                }

                foreach (var workflowState in workflowStateFinalById.OrderBy(item => item.Key))
                {
                    Serializer.SerializeWithLengthPrefix(stream, new SourceIndexWorkflowState
                    {
                        Id = workflowState.Key,
                        IsFinal = workflowState.Value
                    }, PrefixStyle.Base128);
                }

                await WriteAllBytesAsync(normalizedIndexPath, stream.ToArray(), cancellationToken).ConfigureAwait(false);
            }

            return normalizedIndexPath;
        }

        public Task<ISourceItem> GetByIdAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!byId.TryGetValue(id, out var record))
                return Task.FromResult<ISourceItem>(null);

            return Task.FromResult(CreateSourceItem(record, context));
        }

        public Task<ISourceItem> GetByPathAsync(string path, IPathContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (string.IsNullOrWhiteSpace(path))
                return Task.FromResult<ISourceItem>(null);

            return byPath.TryGetValue(path, out var id) ? GetByIdAsync(id, context, cancellationToken) : Task.FromResult<ISourceItem>(null);
        }

        public async Task<IReadOnlyList<ISourceItem>> GetChildrenAsync(Guid parentId, IPathContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!childrenByParentId.TryGetValue(parentId, out var children))
                return Array.Empty<ISourceItem>();

            var result = new List<ISourceItem>();
            foreach (var childId in children)
            {
                var item = await GetByIdAsync(childId, context, cancellationToken).ConfigureAwait(false);
                if (item != null)
                    result.Add(item);
            }

            return result;
        }

        public async Task<IReadOnlyList<ISourceItem>> EnumerateScopeAsync(string rootPath, ScopeKind scope, IPathContext executionContext, CancellationToken cancellationToken = default)
        {
            if (executionContext == null)
                throw new ArgumentNullException(nameof(executionContext));

            var root = await GetByPathAsync(rootPath, executionContext, cancellationToken).ConfigureAwait(false);
            if (root == null)
                return Array.Empty<ISourceItem>();

            var items = new List<ISourceItem>();
            if (scope == ScopeKind.RootOnly)
            {
                items.Add(root);
                return items;
            }

            if (scope == ScopeKind.ChildrenOnly)
            {
                items.AddRange(await GetChildrenAsync(root.Id, executionContext, cancellationToken).ConfigureAwait(false));
                return items;
            }

            if (scope == ScopeKind.RootAndDescendants)
                items.Add(root);

            items.AddRange(await EnumerateDescendantsAsync(root.Id, executionContext, cancellationToken).ConfigureAwait(false));

            return items;
        }

        public async Task<FieldContainer> GetFieldsAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!byId.TryGetValue(id, out var record))
                return new FieldContainer();

            return await context.GetOrAddFieldsAsync(id, async () =>
            {
                var parsed = await parser.ParseAsync(record.FilePath).ConfigureAwait(false);

                return await ConvertToFieldContainerAsync(parsed, context, cancellationToken).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }

        public async Task<string> GetBlobValueAsync(Guid id, IPathContext context, string language = null, string version = null, CancellationToken cancellationToken = default)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!byId.TryGetValue(id, out var record))
                return null;

            return await parser.ParseBlobValueAsync(record.FilePath, language, version).ConfigureAwait(false);
        }

        public Task<string> GetTemplateNameAsync(Guid templateId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(templateNamesById.TryGetValue(templateId, out var templateName) ? templateName : string.Empty);
        }

        public bool TryGetFinalState(Guid stateId, out bool isFinal)
        {
            return workflowStateFinalById.TryGetValue(stateId, out isFinal);
        }

        private async Task IndexFilesAsync(IEnumerable<string> files, Action<int, int> progress = null, CancellationToken cancellationToken = default)
        {
            var fileArray = (files ?? Enumerable.Empty<string>()).ToArray();
            var total = fileArray.Length;
            var parsedItems = new List<ParsedYamlItem>();
            var parsedItemsLock = new object();
            var nextIndex = -1;
            var processed = 0;
            var degreeOfParallelism = Math.Max(1, Math.Min(Environment.ProcessorCount, 8));

            progress?.Invoke(0, total);

            var workers = Enumerable.Range(0, degreeOfParallelism).Select(async _ =>
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var index = Interlocked.Increment(ref nextIndex);
                    if (index >= total)
                        break;

                    var parsed = await parser.ParseHeaderAsync(fileArray[index]).ConfigureAwait(false);
                    if (parsed != null && parsed.Id != Guid.Empty)
                    {
                        lock (parsedItemsLock)
                        {
                            parsedItems.Add(parsed);
                        }
                    }

                    var done = Interlocked.Increment(ref processed);
                    if ((done % 1000) == 0 || done == total)
                        progress?.Invoke(done, total);
                }
            }).ToArray();

            await Task.WhenAll(workers).ConfigureAwait(false);

            foreach (var parsed in parsedItems.OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
                                           .ThenBy(item => item.FilePath, StringComparer.OrdinalIgnoreCase))
            {
                AddIndexedRecord(new IndexedSourceItem(
                    parsed.Id,
                    parsed.ParentId,
                    parsed.TemplateId,
                    parsed.Name,
                    parsed.Path,
                    parsed.FilePath));
            }
        }

        private void IndexRecords(IEnumerable<SourceIndexRecord> records)
        {
            if (records == null)
                return;

            foreach (var record in records)
            {
                if (record == null || record.Id == Guid.Empty)
                    continue;

                AddIndexedRecord(new IndexedSourceItem(
                    record.Id,
                    record.ParentId,
                    record.TemplateId,
                    record.Name,
                    record.Path,
                    record.FilePath));
            }
        }

        private void IndexWorkflowStates(IEnumerable<SourceIndexWorkflowState> workflowStates)
        {
            if (workflowStates == null)
                return;

            foreach (var workflowState in workflowStates)
            {
                if (workflowState == null)
                    continue;

                workflowStateFinalById[workflowState.Id] = workflowState.IsFinal;
            }
        }

        private void AddIndexedRecord(IndexedSourceItem record)
        {
            byId[record.Id] = record;
            byPath[record.Path] = record.Id;

            if (record.ParentId != Guid.Empty)
            {
                if (!childrenByParentId.TryGetValue(record.ParentId, out var list))
                {
                    list = new List<Guid>();
                    childrenByParentId[record.ParentId] = list;
                }

                list.Add(record.Id);
            }

            if (record.Path.StartsWith("/sitecore/templates", StringComparison.OrdinalIgnoreCase) &&
                record.TemplateId == TemplateTemplateId)
                templateNamesById[record.Id] = record.Name;
        }

        private async Task<IReadOnlyList<ISourceItem>> EnumerateDescendantsAsync(Guid rootId, IPathContext context, CancellationToken cancellationToken = default)
        {
            var results = new List<ISourceItem>();
            var stack = new Stack<Guid>();
            if (childrenByParentId.TryGetValue(rootId, out var children))
                foreach (var childId in children)
                    stack.Push(childId);

            while (stack.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var currentId = stack.Pop();
                var item = await GetByIdAsync(currentId, context, cancellationToken).ConfigureAwait(false);
                if (item == null)
                    continue;

                results.Add(item);

                if (childrenByParentId.TryGetValue(currentId, out var childIds))
                    foreach (var childId in childIds)
                        stack.Push(childId);
            }

            return results;
        }

        private ISourceItem CreateSourceItem(IndexedSourceItem record, IPathContext context)
        {
            ISourceItem parent = null;
            if (record.ParentId != Guid.Empty && byId.TryGetValue(record.ParentId, out var parentRecord))
                parent = CreateSourceItem(parentRecord, context);

            return new SourceItem(this, context, parent, record.Id, record.ParentId, record.TemplateId, record.Name, record.Path, record.FilePath);
        }

        private void SeedFieldTypeCache(FieldNormalizationSettings settings)
        {
            if (settings == null)
                return;

            foreach (var fieldId in settings.SeededFieldIds)
            {
                fieldTypeNamesByFieldId.TryAdd(fieldId, CreateCompletedFieldType("tree list"));
            }
        }

        private async Task<FieldContainer> ConvertToFieldContainerAsync(ParsedYamlItem parsed, IPathContext context, CancellationToken cancellationToken)
        {
            var fields = new FieldContainer();

            foreach (var shared in parsed.SharedFields)
            {
                var name = shared.Hint ?? shared.Id?.ToString("B");
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                if (IsBlobField(shared))
                {
                    fields.SetShared(name, FieldContainer.BlobSentinel);
                    continue;
                }

                fields.SetShared(name, await NormalizeFieldValueAsync(parsed, shared, shared.Value, context, cancellationToken).ConfigureAwait(false));
            }

            foreach (var language in parsed.Languages)
            {
                foreach (var field in language.Fields)
                {
                    var name = field.Hint ?? field.Id?.ToString("B");
                    if (string.IsNullOrWhiteSpace(name))
                        continue;

                    if (IsBlobField(field))
                        throw new InvalidOperationException($"Blob fields are not supported in unversioned scope on '{parsed?.Path ?? parsed?.FilePath ?? "(unknown)"}'.");

                    fields.SetUnversioned(language.Language, name, await NormalizeFieldValueAsync(parsed, field, field.Value, context, cancellationToken).ConfigureAwait(false));
                }

                foreach (var version in language.Versions)
                {
                    foreach (var field in version.Fields)
                    {
                        var name = field.Hint ?? field.Id?.ToString("B");
                        if (string.IsNullOrWhiteSpace(name))
                            continue;

                        if (IsBlobField(field))
                        {
                            fields.SetVersioned(language.Language, version.Version.ToString(CultureInfo.InvariantCulture), name, FieldContainer.BlobSentinel);
                            continue;
                        }

                        fields.SetVersioned(language.Language, version.Version.ToString(CultureInfo.InvariantCulture), name, await NormalizeFieldValueAsync(parsed, field, field.Value, context, cancellationToken).ConfigureAwait(false));
                    }
                }
            }

            return fields.Prune();
        }

        private static bool IsBlobField(ParsedYamlField field)
        {
            return field != null &&
                field.IsBlobField &&
                string.Equals(field.Hint, "Blob", StringComparison.OrdinalIgnoreCase);
        }

        private Task<string> NormalizeFieldValueAsync(ParsedYamlItem parsed, ParsedYamlField field, string value, IPathContext context, CancellationToken cancellationToken)
        {
            if (field == null || !field.Id.HasValue || field.Id.Value == Guid.Empty)
                throw new InvalidOperationException($"Cannot resolve field definition id for '{field?.Hint ?? "(unknown)"}' on '{parsed?.Path ?? parsed?.FilePath ?? "(unknown)"}'.");

            return NormalizeFieldValueAsync(field.Id.Value, field, parsed, value, cancellationToken);
        }

        private async Task<string> NormalizeFieldValueAsync(Guid fieldId, ParsedYamlField field, ParsedYamlItem parsed, string value, CancellationToken cancellationToken)
        {
            var fieldTypeName = await GetFieldTypeNameAsync(fieldId, field, parsed, cancellationToken).ConfigureAwait(false);

            if (!normalizationSettings.IsPipeDelimitedFieldType(fieldTypeName))
                return value;

            return NormalizePipeDelimitedValue(value);
        }

        private static string NormalizePipeDelimitedValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return value;

            var values = value
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .ToArray();

            return values.Length > 1 ? string.Join("|", values) : values.FirstOrDefault() ?? value;
        }

        private async Task<string> GetFieldTypeNameAsync(Guid fieldId, ParsedYamlField field, ParsedYamlItem parsed, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var lazy = fieldTypeNamesByFieldId.GetOrAdd(
                fieldId,
                _ => new Lazy<Task<string>>(
                    () => ResolveFieldTypeNameAsync(fieldId, field, parsed, CancellationToken.None),
                    LazyThreadSafetyMode.ExecutionAndPublication));

            return await lazy.Value.ConfigureAwait(false);
        }

        private static Lazy<Task<string>> CreateCompletedFieldType(string fieldTypeName)
        {
            return new Lazy<Task<string>>(
                () => Task.FromResult(fieldTypeName ?? string.Empty),
                LazyThreadSafetyMode.ExecutionAndPublication);
        }

        private async Task<string> ResolveFieldTypeNameAsync(Guid fieldId, ParsedYamlField field, ParsedYamlItem parsed, CancellationToken cancellationToken)
        {
            if (!byId.TryGetValue(fieldId, out var record))
                throw new InvalidOperationException($"Cannot resolve field definition '{fieldId:B}' because the item does not exist in the source repository.");

            var definition = await parser.ParseAsync(record.FilePath).ConfigureAwait(false);
            var typeName = ExtractFieldValue(definition, "Type");
            if (string.IsNullOrWhiteSpace(typeName))
                throw new InvalidOperationException($"Cannot resolve field definition '{fieldId:B}' because its Type field is missing or empty.");

            return typeName.Trim();
        }

        private static string ExtractFieldValue(ParsedYamlItem parsed, string fieldName)
        {
            if (parsed == null || string.IsNullOrWhiteSpace(fieldName))
                return string.Empty;

            foreach (var field in parsed.SharedFields ?? new List<ParsedYamlField>())
            {
                if (IsFieldName(field, fieldName) && !string.IsNullOrWhiteSpace(field.Value))
                    return field.Value;
            }

            foreach (var language in parsed.Languages ?? new List<ParsedYamlLanguage>())
            {
                foreach (var field in language.Fields ?? new List<ParsedYamlField>())
                {
                    if (IsFieldName(field, fieldName) && !string.IsNullOrWhiteSpace(field.Value))
                        return field.Value;
                }

                foreach (var version in language.Versions ?? new List<ParsedYamlVersion>())
                {
                    foreach (var field in version.Fields ?? new List<ParsedYamlField>())
                    {
                        if (IsFieldName(field, fieldName) && !string.IsNullOrWhiteSpace(field.Value))
                            return field.Value;
                    }
                }
            }

            return string.Empty;
        }

        private static bool IsFieldName(ParsedYamlField field, string fieldName)
        {
            return field != null &&
                !string.IsNullOrWhiteSpace(fieldName) &&
                !string.IsNullOrWhiteSpace(field.Hint) &&
                string.Equals(field.Hint, fieldName, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return path;

            var rooted = Path.IsPathRooted(path) ? path : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);

            return Path.GetFullPath(rooted);
        }

        private static YamlSourceRepository CreateFileSystemRepository(string rootPath, FieldNormalizationSettings normalizationSettings)
        {
            if (string.IsNullOrWhiteSpace(rootPath))
                throw new ArgumentException("A source YAML root path is required.", nameof(rootPath));

            var normalizedRoot = NormalizePath(rootPath);
            if (!Directory.Exists(normalizedRoot))
                throw new DirectoryNotFoundException($"Source YAML root not found: {normalizedRoot}");

            return new YamlSourceRepository(string.Empty, normalizedRoot, normalizationSettings);
        }

        private static async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory, 81920, cancellationToken).ConfigureAwait(false);

            return memory.ToArray();
        }

        private static async Task WriteAllBytesAsync(string path, byte[] buffer, CancellationToken cancellationToken)
        {
            using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
            await file.WriteAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
        }

        internal sealed class IndexedSourceItem
        {
            public IndexedSourceItem(Guid id, Guid parentId, Guid templateId, string name, string path, string filePath)
            {
                Id = id;
                ParentId = parentId;
                TemplateId = templateId;
                Name = name ?? string.Empty;
                Path = path ?? string.Empty;
                FilePath = filePath ?? string.Empty;
            }

            public Guid Id { get; }
            public Guid ParentId { get; }
            public Guid TemplateId { get; }
            public string Name { get; }
            public string Path { get; }
            public string FilePath { get; }
        }

    }
}
