using ProtoBuf;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public sealed class YamlSourceRepository : IIndexableSourceRepository
    {
        private readonly YamlSourceParser parser = new YamlSourceParser();
        private readonly Dictionary<Guid, IndexedSourceItem> byId = new Dictionary<Guid, IndexedSourceItem>();
        private readonly Dictionary<string, Guid> byPath = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Guid, List<Guid>> childrenByParentId = new Dictionary<Guid, List<Guid>>();
        private readonly Dictionary<Guid, string> templateNamesById = new Dictionary<Guid, string>();

        public YamlSourceRepository(string rootPath, string databaseName = "web_legacy")
        {
            if (string.IsNullOrWhiteSpace(rootPath))
                throw new ArgumentException("A source YAML root path is required.", nameof(rootPath));

            DatabaseName = databaseName ?? string.Empty;
            CorpusRootPath = NormalizePath(rootPath);
            if (!Directory.Exists(CorpusRootPath))
                throw new DirectoryNotFoundException($"Source YAML root not found: {CorpusRootPath}");

            Files = Directory.GetFiles(CorpusRootPath, "*.yml", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(CorpusRootPath, "*.yaml", SearchOption.AllDirectories))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            IndexFiles(Files);
        }

        private YamlSourceRepository(string databaseName, string corpusRootPath, string indexFilePath, IEnumerable<SourceIndexRecord> records)
        {
            DatabaseName = databaseName ?? string.Empty;
            CorpusRootPath = corpusRootPath ?? string.Empty;
            IndexFilePath = indexFilePath ?? string.Empty;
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

        public static YamlSourceRepository FromIndex(string indexFilePath)
        {
            if (string.IsNullOrWhiteSpace(indexFilePath))
                throw new ArgumentException("An index file path is required.", nameof(indexFilePath));

            var normalizedIndexPath = NormalizePath(indexFilePath);
            if (!File.Exists(normalizedIndexPath))
                throw new FileNotFoundException($"Source index file not found: {normalizedIndexPath}");

            using (var stream = File.Open(normalizedIndexPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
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

                return new YamlSourceRepository(header.DatabaseName, header.CorpusRootPath, normalizedIndexPath, records);
            }
        }

        public string SaveIndex(string indexFilePath)
        {
            if (string.IsNullOrWhiteSpace(indexFilePath))
                throw new ArgumentException("An index file path is required.", nameof(indexFilePath));

            var normalizedIndexPath = NormalizePath(indexFilePath);
            var directory = Path.GetDirectoryName(normalizedIndexPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            using (var stream = File.Open(normalizedIndexPath, FileMode.Create, FileAccess.Write, FileShare.None))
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
            }

            return normalizedIndexPath;
        }

        public SourceItem GetById(Guid id, IPathContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!byId.TryGetValue(id, out var record))
                return null;

            return CreateSourceItem(record, context);
        }

        public SourceItem GetByPath(string path, IPathContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (string.IsNullOrWhiteSpace(path))
                return null;

            return byPath.TryGetValue(path, out var id) ? GetById(id, context) : null;
        }

        public IEnumerable<SourceItem> GetChildren(Guid parentId, IPathContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!childrenByParentId.TryGetValue(parentId, out var children))
                yield break;

            foreach (var childId in children)
            {
                var item = GetById(childId, context);
                if (item != null)
                    yield return item;
            }
        }

        public IEnumerable<SourceItem> EnumerateScope(string rootPath, ScopeKind scope, IPathContext executionContext)
        {
            if (executionContext == null)
                throw new ArgumentNullException(nameof(executionContext));

            var root = GetByPath(rootPath, executionContext);
            if (root == null)
                yield break;

            if (scope == ScopeKind.RootOnly)
            {
                yield return root;
                yield break;
            }

            if (scope == ScopeKind.ChildrenOnly)
            {
                foreach (var child in GetChildren(root.Id, executionContext))
                    yield return child;
                yield break;
            }

            if (scope == ScopeKind.RootAndDescendants)
                yield return root;

            foreach (var descendant in EnumerateDescendants(root.Id, executionContext))
                yield return descendant;
        }

        public FieldContainer GetFields(Guid id, IPathContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (!byId.TryGetValue(id, out var record))
                return new FieldContainer();

            return context.GetOrAddFields(id, () =>
            {
                var parsed = parser.Parse(record.FilePath);
                return ConvertToFieldContainer(parsed);
            });
        }

        public string GetTemplateName(Guid templateId)
        {
            return templateNamesById.TryGetValue(templateId, out var templateName) ? templateName : string.Empty;
        }

        private void IndexFiles(IEnumerable<string> files)
        {
            foreach (var file in files)
            {
                var parsed = parser.ParseHeader(file);
                if (parsed == null || parsed.Id == Guid.Empty)
                    continue;

                AddIndexedRecord(new IndexedSourceItem(
                    parsed.Id,
                    parsed.ParentId,
                    parsed.TemplateId,
                    parsed.Name,
                    parsed.Path,
                    file));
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

            if (record.Path.StartsWith("/sitecore/templates", StringComparison.OrdinalIgnoreCase))
                templateNamesById[record.Id] = record.Name;
        }

        private IEnumerable<SourceItem> EnumerateDescendants(Guid rootId, IPathContext context)
        {
            var stack = new Stack<Guid>();
            if (childrenByParentId.TryGetValue(rootId, out var children))
            {
                foreach (var childId in children)
                    stack.Push(childId);
            }

            while (stack.Count > 0)
            {
                var currentId = stack.Pop();
                var item = GetById(currentId, context);
                if (item == null)
                    continue;

                yield return item;

                if (childrenByParentId.TryGetValue(currentId, out var childIds))
                {
                    foreach (var childId in childIds)
                        stack.Push(childId);
                }
            }
        }

        private SourceItem CreateSourceItem(IndexedSourceItem record, IPathContext context)
        {
            return new SourceItem(this, context, record.Id, record.ParentId, record.TemplateId, record.Name, record.Path, record.FilePath);
        }

        private static FieldContainer ConvertToFieldContainer(ParsedYamlItem parsed)
        {
            var fields = new FieldContainer();

            foreach (var shared in parsed.SharedFields)
            {
                var name = shared.Hint ?? shared.Id?.ToString("B");
                if (!string.IsNullOrWhiteSpace(name))
                    fields.SetShared(name, shared.Value);
            }

            foreach (var language in parsed.Languages)
            {
                foreach (var field in language.Fields)
                {
                    var name = field.Hint ?? field.Id?.ToString("B");
                    if (!string.IsNullOrWhiteSpace(name))
                        fields.SetUnversioned(language.Language, name, field.Value);
                }

                foreach (var version in language.Versions)
                {
                    foreach (var field in version.Fields)
                    {
                        var name = field.Hint ?? field.Id?.ToString("B");
                        if (!string.IsNullOrWhiteSpace(name))
                            fields.SetVersioned(language.Language, version.Version.ToString(CultureInfo.InvariantCulture), name, field.Value);
                    }
                }
            }

            return fields.Prune();
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return path;

            var rooted = Path.IsPathRooted(path)
                ? path
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);

            return Path.GetFullPath(rooted);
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
