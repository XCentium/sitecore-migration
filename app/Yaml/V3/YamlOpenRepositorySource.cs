using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml.Source;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml.V3
{
    internal sealed class YamlOpenRepositorySource : IOpenRepositorySource
    {
        internal const string ProviderName = "yaml";
        internal const string ProviderFormatVersion = "1";
        internal const string LocatorType = "yaml-relative-file";

        private readonly string rootPath;
        private readonly YamlSourceParser parser;
        private readonly FieldNormalizationSettings normalizationSettings;
        private readonly SemaphoreSlim readGate;
        private readonly IReadOnlyDictionary<string, IndexedFile> filesByLocator;
        private readonly IReadOnlyDictionary<Guid, IndexedFile> filesById;
        private readonly ConcurrentDictionary<Guid, Lazy<Task<string>>> fieldTypeNamesByFieldId =
            new ConcurrentDictionary<Guid, Lazy<Task<string>>>();
        private readonly ConcurrentDictionary<Guid, Lazy<Task<bool>>> workflowFinalByStateId =
            new ConcurrentDictionary<Guid, Lazy<Task<bool>>>();
        private readonly CancellationTokenSource lifetimeCancellation = new CancellationTokenSource();
        private int disposed;

        private YamlOpenRepositorySource(
            string rootPath,
            IReadOnlyList<ProviderIndexRecord> indexRecords,
            IReadOnlyDictionary<string, IndexedFile> filesByLocator,
            IReadOnlyDictionary<Guid, IndexedFile> filesById,
            FieldNormalizationSettings normalizationSettings,
            int maxConcurrentReads)
        {
            this.rootPath = rootPath;
            this.filesByLocator = filesByLocator;
            this.filesById = filesById;
            this.normalizationSettings = normalizationSettings ?? FieldNormalizationSettings.Empty;
            parser = new YamlSourceParser();
            readGate = new SemaphoreSlim(maxConcurrentReads, maxConcurrentReads);

            Identity = new RepositoryIdentity(ProviderName, rootPath, ProviderFormatVersion);
            Capabilities = new RepositoryCapabilities
            {
                FieldsResident = false,
                BlobValuesResident = false,
                RefreshMayContactUpstream = true
            };
            IndexRecords = indexRecords;

            foreach (var fieldId in this.normalizationSettings.SeededFieldIds)
                fieldTypeNamesByFieldId.TryAdd(fieldId, CompletedFieldType("tree list"));
        }

        public RepositoryIdentity Identity { get; }
        public RepositoryCapabilities Capabilities { get; }
        public IReadOnlyList<ProviderIndexRecord> IndexRecords { get; }

        internal static async Task<YamlOpenRepositorySource> OpenAsync(
            string rootPath,
            RepositoryIndexSnapshot persistedIndex,
            FieldNormalizationSettings normalizationSettings,
            int maxConcurrentReads,
            CancellationToken cancellationToken)
        {
            if (persistedIndex == null)
                return await ScanAsync(rootPath, normalizationSettings, maxConcurrentReads, cancellationToken).ConfigureAwait(false);

            return OpenPersisted(rootPath, persistedIndex, normalizationSettings, maxConcurrentReads, cancellationToken);
        }

        public async ValueTask<IItemFields> LoadFieldsAsync(
            ProviderItemLocator locator,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            var indexedFile = ResolveLocator(locator);
            ParsedYamlItem parsed;

            try
            {
                parsed = await WithReadGateAsync(
                    () => parser.ParseAsync(indexedFile.FullPath, cancellationToken: cancellationToken),
                    cancellationToken).ConfigureAwait(false);
                ValidateParsedIdentity(parsed, indexedFile.Record, indexedFile.FullPath);
                var container = await ConvertToFieldContainerAsync(parsed, cancellationToken).ConfigureAwait(false);
                var publishedVersions = await ResolvePublishedVersionsAsync(parsed, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return ItemFieldSnapshot.FromContainer(container, publishedVersions);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (RepositoryFormatException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw FormatFailure(indexedFile.FullPath, "field hydration", exception);
            }
        }

        public async ValueTask<string> LoadBlobValueAsync(
            ProviderItemLocator locator,
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            var indexedFile = ResolveLocator(locator);

            try
            {
                var parsed = await WithReadGateAsync(
                    () => parser.ParseAsync(
                        indexedFile.FullPath,
                        includeBlobValues: true,
                        cancellationToken: cancellationToken),
                    cancellationToken).ConfigureAwait(false);
                ValidateParsedIdentity(parsed, indexedFile.Record, indexedFile.FullPath);
                cancellationToken.ThrowIfCancellationRequested();
                return FindBlobValue(parsed, language, version);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw FormatFailure(indexedFile.FullPath, "blob hydration", exception);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            lifetimeCancellation.Cancel();
            var pending = fieldTypeNamesByFieldId.Values
                .Where(value => value.IsValueCreated)
                .Select(value => (Task)value.Value)
                .Concat(workflowFinalByStateId.Values
                    .Where(value => value.IsValueCreated)
                    .Select(value => (Task)value.Value))
                .ToArray();
            try
            {
                await Task.WhenAll(pending).ConfigureAwait(false);
            }
            catch
            {
            }

            readGate.Dispose();
            lifetimeCancellation.Dispose();
        }

        private static async Task<YamlOpenRepositorySource> ScanAsync(
            string rootPath,
            FieldNormalizationSettings normalizationSettings,
            int maxConcurrentReads,
            CancellationToken cancellationToken)
        {
            var parser = new YamlSourceParser();
            var files = Directory
                .EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
                .Where(IsYamlFile)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.Ordinal)
                .ToArray();
            var parsedByIndex = new ParsedYamlItem[files.Length];
            var next = -1;
            var workers = Enumerable.Range(0, Math.Min(maxConcurrentReads, Math.Max(1, files.Length)))
                .Select(async _ =>
                {
                    while (true)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var index = Interlocked.Increment(ref next);
                        if (index >= files.Length)
                            return;

                        try
                        {
                            parsedByIndex[index] = await ParseHeaderAsync(parser, files[index], cancellationToken).ConfigureAwait(false);
                            cancellationToken.ThrowIfCancellationRequested();
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception exception)
                        {
                            throw FormatFailure(files[index], "header parsing", exception);
                        }
                    }
                })
                .ToArray();

            await Task.WhenAll(workers).ConfigureAwait(false);

            var records = new List<ProviderIndexRecord>(files.Length);
            var locators = new Dictionary<string, IndexedFile>(StringComparer.Ordinal);
            var ids = new Dictionary<Guid, IndexedFile>();
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (var index = 0; index < files.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var filePath = files[index];
                var parsed = parsedByIndex[index];
                ValidateHeader(parsed, filePath);

                var relativePath = GetRelativePath(rootPath, filePath);
                var locator = new ProviderItemLocator(LocatorType, relativePath);
                var record = new ProviderIndexRecord(
                    parsed.Id,
                    parsed.ParentId,
                    parsed.TemplateId,
                    parsed.Name,
                    parsed.Path,
                    locator);
                var indexedFile = new IndexedFile(record, filePath);

                if (ids.TryGetValue(record.Id, out var duplicateId))
                    throw new RepositoryFormatException(
                        $"Duplicate YAML item ID '{record.Id:B}' in '{duplicateId.FullPath}' and '{filePath}'.");
                if (paths.TryGetValue(record.Path, out var duplicatePath))
                    throw new RepositoryFormatException(
                        $"Duplicate YAML item path '{record.Path}' in '{duplicatePath}' and '{filePath}'.");

                ids.Add(record.Id, indexedFile);
                paths.Add(record.Path, filePath);
                locators.Add(relativePath, indexedFile);
                records.Add(record);
            }

            return new YamlOpenRepositorySource(
                rootPath,
                records.AsReadOnly(),
                locators,
                ids,
                normalizationSettings,
                maxConcurrentReads);
        }

        private static YamlOpenRepositorySource OpenPersisted(
            string rootPath,
            RepositoryIndexSnapshot persistedIndex,
            FieldNormalizationSettings normalizationSettings,
            int maxConcurrentReads,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!string.Equals(persistedIndex.ProviderName, ProviderName, StringComparison.OrdinalIgnoreCase))
                throw new RepositoryFormatException(
                    $"The persisted index provider '{persistedIndex.ProviderName}' is not compatible with '{ProviderName}'.");
            if (!string.Equals(persistedIndex.ProviderFormatVersion, ProviderFormatVersion, StringComparison.Ordinal))
                throw new RepositoryFormatException(
                    $"Unsupported YAML provider index format '{persistedIndex.ProviderFormatVersion}'. Expected '{ProviderFormatVersion}'.");
            if (!PathsEqual(persistedIndex.CorpusIdentity, rootPath))
                throw new RepositoryFormatException(
                    $"The persisted index belongs to corpus '{persistedIndex.CorpusIdentity}', not '{rootPath}'.");
            if (persistedIndex.Records == null)
                throw new RepositoryFormatException("The persisted YAML index has no records collection.");

            var records = new List<ProviderIndexRecord>(persistedIndex.Records.Count);
            var locators = new Dictionary<string, IndexedFile>(StringComparer.Ordinal);
            var ids = new Dictionary<Guid, IndexedFile>();
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var record in persistedIndex.Records)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ValidatePersistedRecord(record);
                var fullPath = ResolvePersistedPath(rootPath, record.Locator.Value);

                if (ids.TryGetValue(record.Id, out var duplicateId))
                    throw new RepositoryFormatException(
                        $"Duplicate YAML item ID '{record.Id:B}' in locators '{duplicateId.Record.Locator.Value}' and '{record.Locator.Value}'.");
                if (paths.TryGetValue(record.Path, out var duplicatePath))
                    throw new RepositoryFormatException(
                        $"Duplicate YAML item path '{record.Path}' in locators '{duplicatePath}' and '{record.Locator.Value}'.");
                if (locators.ContainsKey(record.Locator.Value))
                    throw new RepositoryFormatException($"Duplicate YAML locator '{record.Locator.Value}'.");

                var indexedFile = new IndexedFile(record, fullPath);
                records.Add(record);
                ids.Add(record.Id, indexedFile);
                paths.Add(record.Path, record.Locator.Value);
                locators.Add(record.Locator.Value, indexedFile);
            }

            return new YamlOpenRepositorySource(
                rootPath,
                records.AsReadOnly(),
                locators,
                ids,
                normalizationSettings,
                maxConcurrentReads);
        }

        private static async Task<ParsedYamlItem> ParseHeaderAsync(
            YamlSourceParser parser,
            string filePath,
            CancellationToken cancellationToken)
        {
            var parsed = await parser.ParseHeaderAsync(filePath, cancellationToken).ConfigureAwait(false);

            // Header parsing exits early when it reaches field data. A valid item with no
            // field sections reaches the empty-result path, so parse that uncommon
            // shape fully before applying V3's strict header validation.
            if (parsed == null || parsed.Id == Guid.Empty)
                parsed = await parser.ParseAsync(filePath, cancellationToken: cancellationToken).ConfigureAwait(false);

            return parsed;
        }

        private async Task<FieldContainer> ConvertToFieldContainerAsync(
            ParsedYamlItem parsed,
            CancellationToken cancellationToken)
        {
            var fields = new FieldContainer();

            foreach (var field in parsed.SharedFields ?? new List<ParsedYamlField>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = RequireFieldName(field, parsed, "shared");
                if (IsBlobField(field))
                    fields.SetShared(name, FieldContainer.BlobSentinel);
                else
                    fields.SetShared(name, await NormalizeFieldValueAsync(field, parsed, cancellationToken).ConfigureAwait(false));
            }

            foreach (var language in parsed.Languages ?? new List<ParsedYamlLanguage>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(language?.Language))
                    throw new RepositoryFormatException($"A language name is missing on YAML item '{Describe(parsed)}'.");

                foreach (var field in language.Fields ?? new List<ParsedYamlField>())
                {
                    var name = RequireFieldName(field, parsed, $"unversioned language '{language.Language}'");
                    if (IsBlobField(field))
                        throw new RepositoryFormatException(
                            $"Blob fields are not supported in unversioned scope on '{Describe(parsed)}'.");

                    fields.SetUnversioned(
                        language.Language,
                        name,
                        await NormalizeFieldValueAsync(field, parsed, cancellationToken).ConfigureAwait(false));
                }

                foreach (var version in language.Versions ?? new List<ParsedYamlVersion>())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (version == null || version.Version <= 0)
                        throw new RepositoryFormatException(
                            $"A positive version number is required for language '{language.Language}' on '{Describe(parsed)}'.");

                    var versionName = version.Version.ToString(CultureInfo.InvariantCulture);
                    foreach (var field in version.Fields ?? new List<ParsedYamlField>())
                    {
                        var name = RequireFieldName(field, parsed, $"language '{language.Language}', version '{versionName}'");
                        var value = IsBlobField(field)
                            ? FieldContainer.BlobSentinel
                            : await NormalizeFieldValueAsync(field, parsed, cancellationToken).ConfigureAwait(false);
                        fields.SetVersioned(language.Language, versionName, name, value);
                    }
                }
            }

            return fields.Prune();
        }

        private async Task<IReadOnlyDictionary<string, string>> ResolvePublishedVersionsAsync(
            ParsedYamlItem parsed,
            CancellationToken cancellationToken)
        {
            var published = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var language in parsed.Languages ?? new List<ParsedYamlLanguage>())
            {
                if (string.IsNullOrWhiteSpace(language?.Language))
                    continue;

                foreach (var version in (language.Versions ?? new List<ParsedYamlVersion>())
                    .Where(candidate => candidate != null && candidate.Version > 0)
                    .OrderByDescending(candidate => candidate.Version))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var neverPublish = FindFieldValue(version.Fields, "__Never publish");
                    if (IsTruthy(neverPublish))
                        continue;

                    var workflowState = FindFieldValue(version.Fields, "__Workflow state");
                    if (string.IsNullOrWhiteSpace(workflowState))
                    {
                        published[language.Language] = version.Version.ToString(CultureInfo.InvariantCulture);
                        break;
                    }

                    if (!Guid.TryParse(workflowState.Trim('{', '}', '"', '\''), out var workflowStateId))
                    {
                        throw new RepositoryFormatException(
                            $"Invalid workflow state '{workflowState}' on '{Describe(parsed)}', language '{language.Language}', version '{version.Version}'.");
                    }

                    if (await GetWorkflowFinalAsync(workflowStateId, cancellationToken).ConfigureAwait(false))
                    {
                        published[language.Language] = version.Version.ToString(CultureInfo.InvariantCulture);
                        break;
                    }
                }
            }

            return published;
        }

        private async Task<bool> GetWorkflowFinalAsync(Guid stateId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var lazy = workflowFinalByStateId.GetOrAdd(
                stateId,
                id => new Lazy<Task<bool>>(
                    () => ResolveWorkflowFinalAsync(id),
                    LazyThreadSafetyMode.ExecutionAndPublication));
            try
            {
                var result = await WaitWithCancellationAsync(lazy.Value, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
            catch
            {
                if (workflowFinalByStateId.TryGetValue(stateId, out var current) && ReferenceEquals(current, lazy))
                    workflowFinalByStateId.TryRemove(stateId, out _);
                throw;
            }
        }

        private async Task<bool> ResolveWorkflowFinalAsync(Guid stateId)
        {
            if (!filesById.TryGetValue(stateId, out var stateFile))
                throw new RepositoryFormatException($"Workflow state '{stateId:B}' does not exist in the YAML repository.");

            var parsed = await WithReadGateAsync(
                () => parser.ParseAsync(stateFile.FullPath, cancellationToken: lifetimeCancellation.Token),
                lifetimeCancellation.Token).ConfigureAwait(false);
            ValidateParsedIdentity(parsed, stateFile.Record, stateFile.FullPath);
            return IsTruthy(FindFieldValue(parsed, "Final"));
        }

        private async Task<string> NormalizeFieldValueAsync(
            ParsedYamlField field,
            ParsedYamlItem parsed,
            CancellationToken cancellationToken)
        {
            if (field == null || !field.Id.HasValue || field.Id.Value == Guid.Empty)
                throw new RepositoryFormatException(
                    $"Cannot resolve field definition ID for '{field?.Hint ?? "(unknown)"}' on '{Describe(parsed)}'.");

            var fieldType = await GetFieldTypeNameAsync(field.Id.Value, cancellationToken).ConfigureAwait(false);
            return normalizationSettings.IsPipeDelimitedFieldType(fieldType)
                ? NormalizePipeDelimitedValue(field.Value)
                : field.Value;
        }

        private async Task<string> GetFieldTypeNameAsync(Guid fieldId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var lazy = fieldTypeNamesByFieldId.GetOrAdd(
                fieldId,
                id => new Lazy<Task<string>>(
                    () => ResolveFieldTypeNameAsync(id),
                    LazyThreadSafetyMode.ExecutionAndPublication));

            try
            {
                var result = await WaitWithCancellationAsync(lazy.Value, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
            catch
            {
                if (fieldTypeNamesByFieldId.TryGetValue(fieldId, out var current) && ReferenceEquals(current, lazy))
                    fieldTypeNamesByFieldId.TryRemove(fieldId, out _);
                throw;
            }
        }

        private async Task<string> ResolveFieldTypeNameAsync(Guid fieldId)
        {
            if (!filesById.TryGetValue(fieldId, out var definitionFile))
                throw new RepositoryFormatException(
                    $"Cannot resolve field definition '{fieldId:B}' because the item does not exist in the YAML repository.");

            var parsed = await WithReadGateAsync(
                () => parser.ParseAsync(definitionFile.FullPath, cancellationToken: lifetimeCancellation.Token),
                lifetimeCancellation.Token).ConfigureAwait(false);
            ValidateParsedIdentity(parsed, definitionFile.Record, definitionFile.FullPath);
            var typeName = FindFieldValue(parsed, "Type");
            if (string.IsNullOrWhiteSpace(typeName))
                throw new RepositoryFormatException(
                    $"Cannot resolve field definition '{fieldId:B}' because its Type field is missing or empty in '{definitionFile.FullPath}'.");

            return typeName.Trim();
        }

        private async Task<T> WithReadGateAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
        {
            await readGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await action().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
            finally
            {
                readGate.Release();
            }
        }

        private IndexedFile ResolveLocator(ProviderItemLocator locator)
        {
            if (locator == null)
                throw new ArgumentNullException(nameof(locator));
            if (!string.Equals(locator.Type, LocatorType, StringComparison.Ordinal))
                throw new ArgumentException(
                    $"Unsupported YAML locator type '{locator.Type}'. Expected '{LocatorType}'.",
                    nameof(locator));
            if (!filesByLocator.TryGetValue(locator.Value, out var indexedFile))
                throw new KeyNotFoundException($"YAML locator '{locator.Value}' is not part of this opened repository.");

            return indexedFile;
        }

        private static void ValidateHeader(ParsedYamlItem parsed, string filePath)
        {
            if (parsed == null)
                throw new RepositoryFormatException($"YAML header parser returned no item for '{filePath}'.");
            if (parsed.Id == Guid.Empty)
                throw new RepositoryFormatException($"YAML item ID is missing or invalid in '{filePath}'.");
            if (parsed.TemplateId == Guid.Empty)
                throw new RepositoryFormatException($"YAML template ID is missing or invalid in '{filePath}'.");
            if (string.IsNullOrWhiteSpace(parsed.Path) || !parsed.Path.StartsWith("/", StringComparison.Ordinal))
                throw new RepositoryFormatException($"YAML item path is missing or invalid in '{filePath}'.");
            if (string.IsNullOrWhiteSpace(parsed.Name))
                throw new RepositoryFormatException($"YAML item name is missing in '{filePath}'.");
        }

        private static void ValidateParsedIdentity(
            ParsedYamlItem parsed,
            ProviderIndexRecord record,
            string filePath)
        {
            ValidateHeader(parsed, filePath);
            if (parsed.Id != record.Id ||
                parsed.ParentId != record.ParentId ||
                parsed.TemplateId != record.TemplateId ||
                !string.Equals(parsed.Name, record.Name, StringComparison.Ordinal) ||
                !string.Equals(parsed.Path, record.Path, StringComparison.OrdinalIgnoreCase))
            {
                throw new RepositoryFormatException(
                    $"YAML item metadata in '{filePath}' no longer matches the opened repository index.");
            }
        }

        private static void ValidatePersistedRecord(ProviderIndexRecord record)
        {
            if (record == null)
                throw new RepositoryFormatException("The persisted YAML index contains a null record.");
            if (record.Id == Guid.Empty ||
                record.TemplateId == Guid.Empty ||
                string.IsNullOrWhiteSpace(record.Name) ||
                string.IsNullOrWhiteSpace(record.Path))
                throw new RepositoryFormatException("The persisted YAML index contains an incomplete item record.");
            if (record.Locator == null ||
                !string.Equals(record.Locator.Type, LocatorType, StringComparison.Ordinal))
                throw new RepositoryFormatException("The persisted YAML index contains an unsupported item locator.");
        }

        private static string ResolvePersistedPath(string rootPath, string locatorValue)
        {
            if (string.IsNullOrWhiteSpace(locatorValue) || Path.IsPathRooted(locatorValue))
                throw new RepositoryFormatException($"Invalid relative YAML locator '{locatorValue}'.");

            var platformRelativePath = locatorValue.Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(rootPath, platformRelativePath));
            var relativeRoundTrip = GetRelativePath(rootPath, fullPath);
            if (!string.Equals(relativeRoundTrip, locatorValue, StringComparison.Ordinal))
                throw new RepositoryFormatException(
                    $"YAML locator '{locatorValue}' escapes the configured corpus or is not canonical.");
            if (!IsYamlFile(fullPath))
                throw new RepositoryFormatException($"YAML locator '{locatorValue}' does not reference a .yml or .yaml file.");

            return fullPath;
        }

        private static string GetRelativePath(string rootPath, string fullPath)
        {
            var rootUri = new Uri(AppendDirectorySeparator(Path.GetFullPath(rootPath)));
            var fileUri = new Uri(Path.GetFullPath(fullPath));
            var relative = Uri.UnescapeDataString(rootUri.MakeRelativeUri(fileUri).ToString());
            if (relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative))
                throw new RepositoryFormatException($"YAML file '{fullPath}' is outside corpus '{rootPath}'.");

            return relative.Replace('\\', '/');
        }

        private static string AppendDirectorySeparator(string path)
        {
            if (path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                path.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                return path;

            return path + Path.DirectorySeparatorChar;
        }

        private static bool PathsEqual(string left, string right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
                return false;

            return string.Equals(
                Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsYamlFile(string path)
        {
            var extension = Path.GetExtension(path);
            return string.Equals(extension, ".yml", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".yaml", StringComparison.OrdinalIgnoreCase);
        }

        private static string RequireFieldName(ParsedYamlField field, ParsedYamlItem item, string scope)
        {
            if (field == null)
                throw new RepositoryFormatException($"A null field exists in {scope} on '{Describe(item)}'.");

            var name = field.Hint ?? field.Id?.ToString("B");
            if (string.IsNullOrWhiteSpace(name))
                throw new RepositoryFormatException($"A field name and ID are missing in {scope} on '{Describe(item)}'.");

            return name;
        }

        private static bool IsBlobField(ParsedYamlField field)
        {
            return field != null &&
                field.IsBlobField &&
                string.Equals(field.Hint, "Blob", StringComparison.OrdinalIgnoreCase);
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

        private static string FindFieldValue(ParsedYamlItem parsed, string fieldName)
        {
            foreach (var field in EnumerateFields(parsed))
            {
                if (field != null &&
                    string.Equals(field.Hint, fieldName, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(field.Value))
                    return field.Value;
            }

            return string.Empty;
        }

        private static async Task<T> WaitWithCancellationAsync<T>(Task<T> task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled)
                return await task.ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false) != task)
                    throw new OperationCanceledException(cancellationToken);
            }

            return await task.ConfigureAwait(false);
        }

        private static string FindFieldValue(IEnumerable<ParsedYamlField> fields, string fieldName)
        {
            foreach (var field in fields ?? Enumerable.Empty<ParsedYamlField>())
                if (field != null && string.Equals(field.Hint, fieldName, StringComparison.OrdinalIgnoreCase))
                    return field.Value;
            return string.Empty;
        }

        private static string FindBlobValue(ParsedYamlItem parsed, string language, int? version)
        {
            var shared = FindBlobValue(parsed?.SharedFields);
            if (!string.IsNullOrWhiteSpace(shared))
                return shared;

            foreach (var candidate in parsed?.Languages ?? new List<ParsedYamlLanguage>())
            {
                if (!string.IsNullOrWhiteSpace(language) &&
                    !string.Equals(candidate?.Language, language, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!version.HasValue)
                {
                    var unversioned = FindBlobValue(candidate?.Fields);
                    if (!string.IsNullOrWhiteSpace(unversioned))
                        return unversioned;
                    continue;
                }

                var selectedVersion = (candidate?.Versions ?? new List<ParsedYamlVersion>())
                    .FirstOrDefault(item => item != null && item.Version == version.Value);
                var versioned = FindBlobValue(selectedVersion?.Fields);
                if (!string.IsNullOrWhiteSpace(versioned))
                    return versioned;
            }

            return null;
        }

        private static string FindBlobValue(IEnumerable<ParsedYamlField> fields)
        {
            var blob = (fields ?? Enumerable.Empty<ParsedYamlField>())
                .FirstOrDefault(IsBlobField);
            return blob?.Value;
        }

        private static bool IsTruthy(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                (value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                 value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                 value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
                 value.Equals("on", StringComparison.OrdinalIgnoreCase));
        }

        private static IEnumerable<ParsedYamlField> EnumerateFields(ParsedYamlItem parsed)
        {
            if (parsed == null)
                yield break;

            foreach (var field in parsed.SharedFields ?? new List<ParsedYamlField>())
                yield return field;
            foreach (var language in parsed.Languages ?? new List<ParsedYamlLanguage>())
            {
                foreach (var field in language.Fields ?? new List<ParsedYamlField>())
                    yield return field;
                foreach (var version in language.Versions ?? new List<ParsedYamlVersion>())
                    foreach (var field in version.Fields ?? new List<ParsedYamlField>())
                        yield return field;
            }
        }

        private static string Describe(ParsedYamlItem item)
        {
            return item?.Path ?? item?.FilePath ?? "(unknown)";
        }

        private static RepositoryFormatException FormatFailure(
            string filePath,
            string operation,
            Exception exception)
        {
            return new RepositoryFormatException(
                $"YAML {operation} failed for '{filePath}': {exception.Message}",
                exception);
        }

        private static Lazy<Task<string>> CompletedFieldType(string value)
        {
            return new Lazy<Task<string>>(
                () => Task.FromResult(value),
                LazyThreadSafetyMode.ExecutionAndPublication);
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref disposed) != 0)
                throw new ObjectDisposedException(nameof(YamlOpenRepositorySource));
        }

        private sealed class IndexedFile
        {
            public IndexedFile(ProviderIndexRecord record, string fullPath)
            {
                Record = record;
                FullPath = fullPath;
            }

            public ProviderIndexRecord Record { get; }
            public string FullPath { get; }
        }
    }
}
