using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

[assembly: InternalsVisibleTo("Nevnet.Sitecore.Migration.Yaml.Tests")]
[assembly: InternalsVisibleTo("Nevnet.Sitecore.Migration.Yaml.Benchmarks")]

namespace Nevnet.Sitecore.Migration.Yaml.Source
{
    internal sealed class YamlSourceParser
    {
        public async Task<ParsedYamlItem> ParseHeaderAsync(string filePath, CancellationToken cancellationToken = default)
        {
            using (var file = OpenFile(filePath))
            using (var reader = new StreamReader(file, detectEncodingFromByteOrderMarks: true))
            {
                var cursor = await LineCursor.CreateAsync(reader, filePath, cancellationToken).ConfigureAwait(false);
                return await ParseItemAsync(cursor, filePath, headerOnly: true, includeBlobValues: false).ConfigureAwait(false);
            }
        }

        public async Task<ParsedYamlItem> ParseAsync(
            string filePath,
            bool includeBlobValues = false,
            CancellationToken cancellationToken = default)
        {
            using (var file = OpenFile(filePath))
            using (var reader = new StreamReader(file, detectEncodingFromByteOrderMarks: true))
            {
                var cursor = await LineCursor.CreateAsync(reader, filePath, cancellationToken).ConfigureAwait(false);
                return await ParseItemAsync(cursor, filePath, headerOnly: false, includeBlobValues).ConfigureAwait(false);
            }
        }

        public async Task<string> ParseBlobValueAsync(
            string filePath,
            string language = null,
            string version = null,
            CancellationToken cancellationToken = default)
        {
            var item = await ParseAsync(filePath, includeBlobValues: true, cancellationToken).ConfigureAwait(false);

            var shared = item.SharedFields.FirstOrDefault(IsPopulatedBlob);
            if (shared != null)
                return shared.Value;

            foreach (var parsedLanguage in item.Languages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!IsLanguageMatch(parsedLanguage.Language, language))
                    continue;

                if (string.IsNullOrWhiteSpace(version))
                {
                    var unversioned = parsedLanguage.Fields.FirstOrDefault(IsPopulatedBlob);
                    if (unversioned != null)
                        return unversioned.Value;
                }

                foreach (var parsedVersion in parsedLanguage.Versions)
                {
                    if (!IsVersionMatch(parsedVersion.Version, version))
                        continue;

                    var field = parsedVersion.Fields.FirstOrDefault(IsPopulatedBlob);
                    if (field != null)
                        return field.Value;
                }
            }

            return null;
        }

        private static FileStream OpenFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("A YAML file path is required.", nameof(filePath));

            return new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);
        }

        private static async Task<ParsedYamlItem> ParseItemAsync(
            LineCursor cursor,
            string filePath,
            bool headerOnly,
            bool includeBlobValues)
        {
            var item = new ParsedYamlItem { FilePath = filePath };
            var keys = new HashSet<string>(StringComparer.Ordinal);

            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End)
                    break;

                cursor.RequireNoLeadingTab();
                if (cursor.Indent != 0)
                    throw cursor.Error("Top-level properties must not be indented.");

                var pair = cursor.ReadKeyValue("top-level property");
                switch (pair.Key)
                {
                    case "ID":
                        RequireUnique(keys, pair.Key, cursor);
                        item.Id = ParseRequiredGuid(pair.Value, pair.Key, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        break;
                    case "Parent":
                        RequireUnique(keys, pair.Key, cursor);
                        item.ParentId = ParseRequiredGuid(pair.Value, pair.Key, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        break;
                    case "Template":
                        RequireUnique(keys, pair.Key, cursor);
                        item.TemplateId = ParseRequiredGuid(pair.Value, pair.Key, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        break;
                    case "Path":
                        RequireUnique(keys, pair.Key, cursor);
                        item.Path = RequireValue(pair.Value, pair.Key, cursor);
                        item.Name = GetLeafName(item.Path, filePath);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        break;
                    case "SharedFields":
                        RequireUnique(keys, pair.Key, cursor);
                        RequireCollectionMarker(pair.Value, pair.Key, cursor);
                        ValidateHeader(item, keys, cursor);
                        if (headerOnly)
                            return FinalizeHeader(item, filePath);

                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        item.SharedFields = await ParseFieldsAsync(cursor, 0, includeBlobValues).ConfigureAwait(false);
                        break;
                    case "Languages":
                        RequireUnique(keys, pair.Key, cursor);
                        RequireCollectionMarker(pair.Value, pair.Key, cursor);
                        ValidateHeader(item, keys, cursor);
                        if (headerOnly)
                            return FinalizeHeader(item, filePath);

                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        item.Languages = await ParseLanguagesAsync(cursor, 0, includeBlobValues).ConfigureAwait(false);
                        break;
                    default:
                        await SkipUnknownPropertyAsync(cursor, 0, pair.Value).ConfigureAwait(false);
                        break;
                }
            }

            ValidateHeader(item, keys, cursor);
            return FinalizeHeader(item, filePath);
        }

        private static async Task<List<ParsedYamlField>> ParseFieldsAsync(
            LineCursor cursor,
            int listIndent,
            bool includeBlobValues)
        {
            var fields = new List<ParsedYamlField>();
            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End)
                    break;

                cursor.RequireNoLeadingTab();
                if (cursor.Indent < listIndent)
                    break;
                if (cursor.Indent == listIndent && !cursor.IsListItem)
                    break;
                if (cursor.Indent != listIndent)
                    throw cursor.Error($"Field list items must be indented exactly {listIndent} spaces.");

                fields.Add(await ParseFieldAsync(cursor, listIndent, includeBlobValues).ConfigureAwait(false));
            }

            return fields;
        }

        private static async Task<ParsedYamlField> ParseFieldAsync(
            LineCursor cursor,
            int itemIndent,
            bool includeBlobValues)
        {
            var field = new ParsedYamlField();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var first = cursor.ReadListItemKeyValue("field");
            await ApplyFieldPropertyAsync(
                field,
                keys,
                first,
                cursor,
                itemIndent,
                includeBlobValues,
                itemIndent + 2).ConfigureAwait(false);
            if (!cursor.WasAdvancedByProperty)
                await cursor.AdvanceAsync().ConfigureAwait(false);

            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End || cursor.Indent <= itemIndent)
                    break;

                cursor.RequireNoLeadingTab();
                var propertyIndent = itemIndent + 2;
                if (cursor.Indent != propertyIndent || cursor.IsListItem)
                    throw cursor.Error($"Field properties must be indented exactly {propertyIndent} spaces.");

                var pair = cursor.ReadKeyValue("field property");
                await ApplyFieldPropertyAsync(field, keys, pair, cursor, propertyIndent, includeBlobValues).ConfigureAwait(false);
                if (!cursor.WasAdvancedByProperty)
                    await cursor.AdvanceAsync().ConfigureAwait(false);
            }

            if (!keys.Contains("ID"))
                throw cursor.ErrorAtPrevious("A field record is missing the required field definition ID ('ID' property).");
            if (!keys.Contains("Hint") || string.IsNullOrWhiteSpace(field.Hint))
                throw cursor.ErrorAtPrevious("A field record is missing the required 'Hint' property.");
            if (!keys.Contains("Value"))
                throw cursor.ErrorAtPrevious("A field record is missing the required 'Value' property.");

            if (field.IsBlobField && !includeBlobValues)
                field.Value = null;

            return field;
        }

        private static async Task ApplyFieldPropertyAsync(
            ParsedYamlField field,
            HashSet<string> keys,
            KeyValue pair,
            LineCursor cursor,
            int propertyIndent,
            bool includeBlobValues,
            int? unknownNestedBoundary = null)
        {
            cursor.WasAdvancedByProperty = false;
            switch (pair.Key)
            {
                case "ID":
                    RequireUnique(keys, pair.Key, cursor);
                    field.Id = ParseRequiredGuid(pair.Value, "field ID", cursor);
                    break;
                case "Hint":
                    RequireUnique(keys, pair.Key, cursor);
                    field.Hint = RequireValue(pair.Value, pair.Key, cursor);
                    field.IsBlobField = string.Equals(field.Hint, "Blob", StringComparison.OrdinalIgnoreCase);
                    break;
                case "Value":
                    RequireUnique(keys, pair.Key, cursor);
                    if (pair.Value == "|")
                    {
                        if (field.IsBlobField && !includeBlobValues)
                            await SkipBlockScalarAsync(cursor, propertyIndent).ConfigureAwait(false);
                        else
                            field.Value = await ReadBlockScalarAsync(cursor, propertyIndent).ConfigureAwait(false);

                        cursor.WasAdvancedByProperty = true;
                    }
                    else
                    {
                        if (IsUnsupportedBlockScalarIndicator(pair.Value))
                            throw cursor.Error(
                                $"Block scalar indicator '{pair.Value}' is not supported; Sitecore field values must use '|'.");
                        field.Value = Unquote(pair.Value);
                    }

                    break;
                default:
                    await SkipUnknownPropertyAsync(
                        cursor,
                        propertyIndent,
                        pair.Value,
                        unknownNestedBoundary).ConfigureAwait(false);
                    cursor.WasAdvancedByProperty = true;
                    break;
            }
        }

        private static async Task<List<ParsedYamlLanguage>> ParseLanguagesAsync(
            LineCursor cursor,
            int listIndent,
            bool includeBlobValues)
        {
            var languages = new List<ParsedYamlLanguage>();
            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End)
                    break;

                cursor.RequireNoLeadingTab();
                if (cursor.Indent < listIndent)
                    break;
                if (cursor.Indent == listIndent && !cursor.IsListItem)
                    break;
                if (cursor.Indent != listIndent)
                    throw cursor.Error($"Language list items must be indented exactly {listIndent} spaces.");

                languages.Add(await ParseLanguageAsync(cursor, listIndent, includeBlobValues).ConfigureAwait(false));
            }

            return languages;
        }

        private static async Task<ParsedYamlLanguage> ParseLanguageAsync(
            LineCursor cursor,
            int itemIndent,
            bool includeBlobValues)
        {
            var language = new ParsedYamlLanguage();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var first = cursor.ReadListItemKeyValue("language");
            if (first.Key == "Language")
            {
                ApplyLanguageScalar(language, keys, first, cursor);
                await cursor.AdvanceAsync().ConfigureAwait(false);
            }
            else
            {
                await SkipUnknownPropertyAsync(
                    cursor,
                    itemIndent,
                    first.Value,
                    itemIndent + 2).ConfigureAwait(false);
            }

            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End || cursor.Indent <= itemIndent)
                    break;

                cursor.RequireNoLeadingTab();
                var propertyIndent = itemIndent + 2;
                if (cursor.Indent != propertyIndent || cursor.IsListItem)
                    throw cursor.Error($"Language properties must be indented exactly {propertyIndent} spaces.");

                var pair = cursor.ReadKeyValue("language property");
                switch (pair.Key)
                {
                    case "Language":
                        ApplyLanguageScalar(language, keys, pair, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        break;
                    case "Fields":
                        RequireUnique(keys, pair.Key, cursor);
                        RequireCollectionMarker(pair.Value, pair.Key, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        language.Fields = await ParseFieldsAsync(cursor, propertyIndent, includeBlobValues).ConfigureAwait(false);
                        break;
                    case "Versions":
                        RequireUnique(keys, pair.Key, cursor);
                        RequireCollectionMarker(pair.Value, pair.Key, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        language.Versions = await ParseVersionsAsync(cursor, propertyIndent, includeBlobValues).ConfigureAwait(false);
                        break;
                    default:
                        await SkipUnknownPropertyAsync(cursor, propertyIndent, pair.Value).ConfigureAwait(false);
                        break;
                }
            }

            if (!keys.Contains("Language") || string.IsNullOrWhiteSpace(language.Language))
                throw cursor.ErrorAtPrevious("A language record is missing the required 'Language' property.");

            return language;
        }

        private static void ApplyLanguageScalar(
            ParsedYamlLanguage language,
            HashSet<string> keys,
            KeyValue pair,
            LineCursor cursor)
        {
            if (pair.Key == "Language")
            {
                RequireUnique(keys, pair.Key, cursor);
                language.Language = RequireValue(pair.Value, pair.Key, cursor);
            }
        }

        private static async Task<List<ParsedYamlVersion>> ParseVersionsAsync(
            LineCursor cursor,
            int listIndent,
            bool includeBlobValues)
        {
            var versions = new List<ParsedYamlVersion>();
            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End)
                    break;

                cursor.RequireNoLeadingTab();
                if (cursor.Indent < listIndent)
                    break;
                if (cursor.Indent == listIndent && !cursor.IsListItem)
                    break;
                if (cursor.Indent != listIndent)
                    throw cursor.Error($"Version list items must be indented exactly {listIndent} spaces.");

                versions.Add(await ParseVersionAsync(cursor, listIndent, includeBlobValues).ConfigureAwait(false));
            }

            return versions;
        }

        private static async Task<ParsedYamlVersion> ParseVersionAsync(
            LineCursor cursor,
            int itemIndent,
            bool includeBlobValues)
        {
            var version = new ParsedYamlVersion();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var first = cursor.ReadListItemKeyValue("version");
            if (first.Key == "Version")
            {
                ApplyVersionScalar(version, keys, first, cursor);
                await cursor.AdvanceAsync().ConfigureAwait(false);
            }
            else
            {
                await SkipUnknownPropertyAsync(
                    cursor,
                    itemIndent,
                    first.Value,
                    itemIndent + 2).ConfigureAwait(false);
            }

            while (!cursor.End)
            {
                await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (cursor.End || cursor.Indent <= itemIndent)
                    break;

                cursor.RequireNoLeadingTab();
                var propertyIndent = itemIndent + 2;
                if (cursor.Indent != propertyIndent || cursor.IsListItem)
                    throw cursor.Error($"Version properties must be indented exactly {propertyIndent} spaces.");

                var pair = cursor.ReadKeyValue("version property");
                switch (pair.Key)
                {
                    case "Version":
                        ApplyVersionScalar(version, keys, pair, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        break;
                    case "Fields":
                        RequireUnique(keys, pair.Key, cursor);
                        RequireCollectionMarker(pair.Value, pair.Key, cursor);
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        version.Fields = await ParseFieldsAsync(cursor, propertyIndent, includeBlobValues).ConfigureAwait(false);
                        break;
                    default:
                        await SkipUnknownPropertyAsync(cursor, propertyIndent, pair.Value).ConfigureAwait(false);
                        break;
                }
            }

            if (!keys.Contains("Version"))
                throw cursor.ErrorAtPrevious("A version record is missing the required 'Version' property.");

            return version;
        }

        private static void ApplyVersionScalar(
            ParsedYamlVersion version,
            HashSet<string> keys,
            KeyValue pair,
            LineCursor cursor)
        {
            if (pair.Key != "Version")
                return;

            RequireUnique(keys, pair.Key, cursor);
            var raw = Unquote(pair.Value);
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
                throw cursor.Error($"Property 'Version' must be a positive integer; found '{raw}'.");

            version.Version = parsed;
        }

        private static async Task<string> ReadBlockScalarAsync(LineCursor cursor, int scalarIndent)
        {
            var blockLines = new List<string>();
            await cursor.AdvanceAsync().ConfigureAwait(false);

            while (!cursor.End)
            {
                if (string.IsNullOrWhiteSpace(cursor.Current))
                {
                    blockLines.Add(string.Empty);
                    await cursor.AdvanceAsync().ConfigureAwait(false);
                    continue;
                }

                if (cursor.Indent <= scalarIndent)
                    break;

                var contentIndent = Math.Min(cursor.Current.Length, scalarIndent + 2);
                blockLines.Add(cursor.Current.Substring(contentIndent));
                await cursor.AdvanceAsync().ConfigureAwait(false);
            }

            return string.Join(Environment.NewLine, blockLines).TrimEnd();
        }

        private static async Task SkipBlockScalarAsync(LineCursor cursor, int scalarIndent)
        {
            await cursor.AdvanceAsync().ConfigureAwait(false);
            while (!cursor.End)
            {
                if (!string.IsNullOrWhiteSpace(cursor.Current) && cursor.Indent <= scalarIndent)
                    break;

                await cursor.AdvanceAsync().ConfigureAwait(false);
            }
        }

        private static async Task SkipUnknownPropertyAsync(
            LineCursor cursor,
            int propertyIndent,
            string value,
            int? nestedBoundary = null)
        {
            if (value == "|")
            {
                await SkipBlockScalarAsync(cursor, propertyIndent).ConfigureAwait(false);
                return;
            }

            await cursor.AdvanceAsync().ConfigureAwait(false);
            if (!string.IsNullOrEmpty(value))
                return;

            while (!cursor.End)
            {
                cursor.RequireNoLeadingTab();
                if (!string.IsNullOrWhiteSpace(cursor.Current) &&
                    cursor.Indent <= (nestedBoundary ?? propertyIndent))
                    break;

                await cursor.AdvanceAsync().ConfigureAwait(false);
            }
        }

        private static void ValidateHeader(ParsedYamlItem item, HashSet<string> keys, LineCursor cursor)
        {
            if (!keys.Contains("ID"))
                throw cursor.ErrorAtPrevious("The required top-level property 'ID' is missing.");
            if (!keys.Contains("Parent"))
                throw cursor.ErrorAtPrevious("The required top-level property 'Parent' is missing.");
            if (!keys.Contains("Template"))
                throw cursor.ErrorAtPrevious("The required top-level property 'Template' is missing.");
            if (!keys.Contains("Path") || string.IsNullOrWhiteSpace(item.Path))
                throw cursor.ErrorAtPrevious("The required top-level property 'Path' is missing.");
        }

        private static ParsedYamlItem FinalizeHeader(ParsedYamlItem item, string filePath)
        {
            if (string.IsNullOrWhiteSpace(item.Name))
                item.Name = GetLeafName(item.Path, filePath);

            return item;
        }

        private static void RequireUnique(HashSet<string> keys, string key, LineCursor cursor)
        {
            if (!keys.Add(key))
                throw cursor.Error($"Property '{key}' appears more than once in the same record.");
        }

        private static void RequireCollectionMarker(string value, string key, LineCursor cursor)
        {
            if (!string.IsNullOrWhiteSpace(value))
                throw cursor.Error($"Collection property '{key}' must not have an inline value.");
        }

        private static Guid ParseRequiredGuid(string value, string key, LineCursor cursor)
        {
            var raw = Unquote(value).Trim('{', '}');
            if (!Guid.TryParse(raw, out var id))
                throw cursor.Error($"Property '{key}' must contain a valid GUID; found '{raw}'.");

            return id;
        }

        private static string RequireValue(string value, string key, LineCursor cursor)
        {
            var parsed = Unquote(value);
            if (string.IsNullOrWhiteSpace(parsed))
                throw cursor.Error($"Property '{key}' requires a value.");

            return parsed;
        }

        private static bool IsPopulatedBlob(ParsedYamlField field)
        {
            return field != null && field.IsBlobField && !string.IsNullOrWhiteSpace(field.Value);
        }

        private static bool IsLanguageMatch(string candidate, string target)
        {
            return string.IsNullOrWhiteSpace(target) ||
                string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsVersionMatch(int candidate, string target)
        {
            return string.IsNullOrWhiteSpace(target) ||
                string.Equals(candidate.ToString(CultureInfo.InvariantCulture), target, StringComparison.OrdinalIgnoreCase);
        }

        private static string Unquote(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var trimmed = value.Trim();
            if (trimmed.Length >= 2 &&
                ((trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"') ||
                 (trimmed[0] == '\'' && trimmed[trimmed.Length - 1] == '\'')))
            {
                return trimmed.Substring(1, trimmed.Length - 2);
            }

            return trimmed;
        }

        private static bool IsUnsupportedBlockScalarIndicator(string value)
        {
            return value == "|-" || value == "|+" || value == ">" || value == ">-" || value == ">+";
        }

        private static string GetLeafName(string path, string filePath)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                var segments = path.TrimEnd('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length > 0)
                    return segments[segments.Length - 1];
            }

            return Path.GetFileNameWithoutExtension(filePath) ?? string.Empty;
        }

        private readonly struct KeyValue
        {
            public KeyValue(string key, string value)
            {
                Key = key;
                Value = value;
            }

            public string Key { get; }
            public string Value { get; }
        }

        private sealed class LineCursor
        {
            private readonly TextReader reader;
            private readonly CancellationToken cancellationToken;
            private readonly string filePath;

            private LineCursor(TextReader reader, string filePath, CancellationToken cancellationToken)
            {
                this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
                this.filePath = filePath;
                this.cancellationToken = cancellationToken;
            }

            public bool End => Current == null;
            public string Current { get; private set; }
            public int LineNumber { get; private set; }
            public int PreviousLineNumber { get; private set; }
            public bool WasAdvancedByProperty { get; set; }

            public int Indent
            {
                get
                {
                    if (string.IsNullOrEmpty(Current))
                        return 0;

                    var count = 0;
                    while (count < Current.Length && Current[count] == ' ')
                        count++;

                    return count;
                }
            }

            public bool IsListItem
            {
                get
                {
                    var start = Indent;
                    return Current != null &&
                        start + 1 < Current.Length &&
                        Current[start] == '-' &&
                        Current[start + 1] == ' ';
                }
            }

            public static async Task<LineCursor> CreateAsync(
                TextReader reader,
                string filePath,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var cursor = new LineCursor(reader, filePath, cancellationToken);
                await cursor.AdvanceAsync().ConfigureAwait(false);
                return cursor;
            }

            public async Task AdvanceAsync()
            {
                cancellationToken.ThrowIfCancellationRequested();
                PreviousLineNumber = LineNumber;
                Current = await reader.ReadLineAsync().ConfigureAwait(false);
                LineNumber++;
                cancellationToken.ThrowIfCancellationRequested();
            }

            public async Task SkipBlankAndDocumentMarkersAsync()
            {
                while (!End)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var trimmed = Current.Trim();
                    if (trimmed.Length == 0 || trimmed == "---" || trimmed == "...")
                    {
                        await AdvanceAsync().ConfigureAwait(false);
                        continue;
                    }

                    break;
                }
            }

            public KeyValue ReadKeyValue(string description)
            {
                return SplitKeyValue(Current, Indent, description);
            }

            public KeyValue ReadListItemKeyValue(string description)
            {
                if (!IsListItem)
                    throw Error($"Expected a {description} list item beginning with '- '.");

                return SplitKeyValue(Current, Indent + 2, description + " property");
            }

            public void RequireNoLeadingTab()
            {
                if (!string.IsNullOrEmpty(Current) && Current.TakeWhile(char.IsWhiteSpace).Any(character => character == '\t'))
                    throw Error("Tabs are not allowed for YAML indentation.");
            }

            public FormatException Error(string message)
            {
                return new FormatException($"Invalid YAML in '{filePath}' at line {Math.Max(1, LineNumber)}: {message}");
            }

            public FormatException ErrorAtPrevious(string message)
            {
                var line = Math.Max(1, PreviousLineNumber == 0 ? LineNumber : PreviousLineNumber);
                return new FormatException($"Invalid YAML in '{filePath}' at line {line}: {message}");
            }

            private KeyValue SplitKeyValue(string line, int start, string description)
            {
                var separator = line.IndexOf(':', start);
                if (separator < 0)
                    throw Error($"Expected {description} in 'Name: value' form.");

                var key = line.Substring(start, separator - start).Trim();
                if (key.Length == 0)
                    throw Error($"The {description} name is empty.");

                return new KeyValue(key, line.Substring(separator + 1).Trim());
            }
        }
    }

    internal sealed class ParsedYamlItem
    {
        public Guid Id { get; set; }
        public Guid ParentId { get; set; }
        public Guid TemplateId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public List<ParsedYamlField> SharedFields { get; set; } = new List<ParsedYamlField>();
        public List<ParsedYamlLanguage> Languages { get; set; } = new List<ParsedYamlLanguage>();
    }

    internal sealed class ParsedYamlField
    {
        public Guid? Id { get; set; }
        public string Hint { get; set; }
        public string Value { get; set; }
        public bool IsBlobField { get; set; }
    }

    internal sealed class ParsedYamlLanguage
    {
        public string Language { get; set; } = string.Empty;
        public List<ParsedYamlField> Fields { get; set; } = new List<ParsedYamlField>();
        public List<ParsedYamlVersion> Versions { get; set; } = new List<ParsedYamlVersion>();
    }

    internal sealed class ParsedYamlVersion
    {
        public int Version { get; set; }
        public List<ParsedYamlField> Fields { get; set; } = new List<ParsedYamlField>();
    }
}
