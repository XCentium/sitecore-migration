using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml.Source
{
    internal sealed class YamlSourceParser
    {
        public async Task<ParsedYamlItem> ParseHeaderAsync(string filePath)
        {
            using (var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true))
            using (var reader = new StreamReader(file))
            {
                var cursor = await LineCursor.CreateAsync(reader).ConfigureAwait(false);
                var item = new ParsedYamlItem { FilePath = filePath };

                while (!cursor.End)
                {
                    await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                    if (cursor.End)
                        break;

                    var line = cursor.Current;
                    if (line == null)
                        break;

                    if (Indent(line) != 0)
                    {
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        continue;
                    }

                    var (key, value) = SplitKeyValue(line);
                    switch (key)
                    {
                        case "ID":
                            item.Id = ParseGuid(value);
                            break;
                        case "Parent":
                            item.ParentId = ParseGuid(value);
                            break;
                        case "Template":
                            item.TemplateId = ParseGuid(value);
                            break;
                        case "Path":
                            item.Path = Unquote(value);
                            item.Name = GetLeafName(item.Path, filePath);
                            break;
                        case "SharedFields":
                        case "Languages":
                            return FinalizeHeader(item, filePath);
                    }

                    await cursor.AdvanceAsync().ConfigureAwait(false);
                }
            }

            return FinalizeHeader(new ParsedYamlItem { FilePath = filePath }, filePath);
        }

        public async Task<ParsedYamlItem> ParseAsync(string filePath, bool includeBlobValues = false)
        {
            using (var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true))
            using (var reader = new StreamReader(file))
            {
                var cursor = await LineCursor.CreateAsync(reader).ConfigureAwait(false);
                var item = new ParsedYamlItem { FilePath = filePath };

                while (!cursor.End)
                {
                    await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                    if (cursor.End)
                        break;

                    var line = cursor.Current;
                    if (line == null)
                        break;

                    if (Indent(line) != 0)
                    {
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        continue;
                    }

                    var (key, value) = SplitKeyValue(line);
                    switch (key)
                    {
                        case "ID":
                            item.Id = ParseGuid(value);
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            break;
                        case "Parent":
                            item.ParentId = ParseGuid(value);
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            break;
                        case "Template":
                            item.TemplateId = ParseGuid(value);
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            break;
                        case "Path":
                            item.Path = Unquote(value);
                            item.Name = GetLeafName(item.Path, filePath);
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            break;
                        case "SharedFields":
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            item.SharedFields = await ParseFieldsAsync(cursor, 0, includeBlobValues).ConfigureAwait(false);
                            break;
                        case "Languages":
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            item.Languages = await ParseLanguagesAsync(cursor, 0, includeBlobValues).ConfigureAwait(false);
                            break;
                        default:
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            break;
                    }
                }

                return FinalizeHeader(item, filePath);
            }
        }

        public async Task<string> ParseBlobValueAsync(string filePath, string language = null, string version = null)
        {
            using (var file = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true))
            using (var reader = new StreamReader(file))
            {
                var cursor = await LineCursor.CreateAsync(reader).ConfigureAwait(false);

                while (!cursor.End)
                {
                    await cursor.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                    if (cursor.End)
                        break;

                    var line = cursor.Current;
                    if (line == null)
                        break;

                    if (Indent(line) != 0)
                    {
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                        continue;
                    }

                    var (key, value) = SplitKeyValue(line);
                    var handled = false;
                    switch (key)
                    {
                        case "SharedFields":
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            var sharedBlob = await FindBlobInFieldsAsync(cursor, 0).ConfigureAwait(false);
                            if (!string.IsNullOrWhiteSpace(sharedBlob))
                                return sharedBlob;
                            handled = true;
                            break;
                        case "Languages":
                            await cursor.AdvanceAsync().ConfigureAwait(false);
                            var languageBlob = await FindBlobInLanguagesAsync(cursor, 0, language, version).ConfigureAwait(false);
                            if (!string.IsNullOrWhiteSpace(languageBlob))
                                return languageBlob;
                            handled = true;
                            break;
                    }

                    if (!handled)
                        await cursor.AdvanceAsync().ConfigureAwait(false);
                }
            }

            return null;
        }

        private static ParsedYamlItem FinalizeHeader(ParsedYamlItem item, string filePath)
        {
            if (string.IsNullOrWhiteSpace(item.Name))
                item.Name = GetLeafName(item.Path, filePath);

            return item;
        }

        private static async Task<List<ParsedYamlField>> ParseFieldsAsync(LineCursor reader, int listIndent, bool includeBlobValues)
        {
            var fields = new List<ParsedYamlField>();
            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                fields.Add(await ParseFieldItemAsync(reader, listIndent, includeBlobValues).ConfigureAwait(false));
            }

            return fields;
        }

        private static async Task<ParsedYamlField> ParseFieldItemAsync(LineCursor reader, int itemIndent, bool includeBlobValues)
        {
            var field = new ParsedYamlField();
            var line = reader.Current.TrimStart();
            var afterDash = line.Substring(2).TrimStart();
            if (!string.IsNullOrWhiteSpace(afterDash))
            {
                var (key, value) = SplitKeyValue(afterDash);
                await ApplyFieldValueAsync(field, key, value, reader, itemIndent, includeBlobValues).ConfigureAwait(false);
            }

            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var next = reader.Current;
                if (next == null || Indent(next) <= itemIndent)
                    break;

                var (key, value) = SplitKeyValue(next);
                var consumed = await ApplyFieldValueAsync(field, key, value, reader, Indent(next), includeBlobValues).ConfigureAwait(false);
                if (!consumed)
                    await reader.AdvanceAsync().ConfigureAwait(false);
            }

            return field;
        }

        private static async Task<bool> ApplyFieldValueAsync(ParsedYamlField field, string key, string value, LineCursor reader, int currentIndent, bool includeBlobValues)
        {
            switch (key)
            {
                case "ID":
                    field.Id = ParseGuid(value);
                    return false;
                case "Hint":
                    field.Hint = Unquote(value);
                    field.IsBlobField = string.Equals(field.Hint, "Blob", StringComparison.OrdinalIgnoreCase);
                    return false;
                case "Value":
                    if (field.IsBlobField && !includeBlobValues)
                    {
                        if (value == "|")
                            await SkipBlockScalarAsync(reader, currentIndent).ConfigureAwait(false);
                        else
                            field.Value = null;

                        return value == "|";
                    }

                    field.Value = value == "|" ? await ReadBlockScalarAsync(reader, currentIndent).ConfigureAwait(false) : Unquote(value);
                    return value == "|";
            }

            return false;
        }

        private static async Task<List<ParsedYamlLanguage>> ParseLanguagesAsync(LineCursor reader, int listIndent, bool includeBlobValues)
        {
            var languages = new List<ParsedYamlLanguage>();
            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                languages.Add(await ParseLanguageItemAsync(reader, listIndent, includeBlobValues).ConfigureAwait(false));
            }

            return languages;
        }

        private static async Task<ParsedYamlLanguage> ParseLanguageItemAsync(LineCursor reader, int itemIndent, bool includeBlobValues)
        {
            var language = new ParsedYamlLanguage();
            var line = reader.Current.TrimStart();
            var afterDash = line.Substring(2).TrimStart();
            if (!string.IsNullOrWhiteSpace(afterDash))
            {
                var (key, value) = SplitKeyValue(afterDash);
                if (key == "Language")
                    language.Language = Unquote(value);
            }

            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var next = reader.Current;
                if (next == null || Indent(next) <= itemIndent)
                    break;

                var (key, value) = SplitKeyValue(next);
                if (key == "Language")
                    language.Language = Unquote(value);
                else if (key == "Fields")
                {
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    language.Fields = await ParseFieldsAsync(reader, Indent(next), includeBlobValues).ConfigureAwait(false);
                    continue;
                }
                else if (key == "Versions")
                {
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    language.Versions = await ParseVersionsAsync(reader, Indent(next), includeBlobValues).ConfigureAwait(false);
                    continue;
                }

                await reader.AdvanceAsync().ConfigureAwait(false);
            }

            return language;
        }

        private static async Task<List<ParsedYamlVersion>> ParseVersionsAsync(LineCursor reader, int listIndent, bool includeBlobValues)
        {
            var versions = new List<ParsedYamlVersion>();
            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                versions.Add(await ParseVersionItemAsync(reader, listIndent, includeBlobValues).ConfigureAwait(false));
            }

            return versions;
        }

        private static async Task<ParsedYamlVersion> ParseVersionItemAsync(LineCursor reader, int itemIndent, bool includeBlobValues)
        {
            var version = new ParsedYamlVersion();
            var line = reader.Current.TrimStart();
            var afterDash = line.Substring(2).TrimStart();
            if (!string.IsNullOrWhiteSpace(afterDash))
            {
                var (key, value) = SplitKeyValue(afterDash);
                if (key == "Version")
                    version.Version = ParseInt(value);
            }

            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var next = reader.Current;
                if (next == null || Indent(next) <= itemIndent)
                    break;

                var (key, value) = SplitKeyValue(next);
                if (key == "Version")
                    version.Version = ParseInt(value);
                else if (key == "Fields")
                {
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    version.Fields = await ParseFieldsAsync(reader, Indent(next), includeBlobValues).ConfigureAwait(false);
                    continue;
                }

                await reader.AdvanceAsync().ConfigureAwait(false);
            }

            return version;
        }

        private static async Task<string> ReadBlockScalarAsync(LineCursor reader, int scalarIndent)
        {
            var blockLines = new List<string>();
            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                var line = reader.Current;
                if (line == null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                {
                    blockLines.Add(string.Empty);
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    continue;
                }

                var indent = Indent(line);
                if (indent <= scalarIndent)
                    break;

                blockLines.Add(line.Substring(Math.Min(line.Length, scalarIndent + 2)));
                await reader.AdvanceAsync().ConfigureAwait(false);
            }

            return string.Join(Environment.NewLine, blockLines).TrimEnd();
        }

        private static async Task<string> FindBlobInFieldsAsync(LineCursor reader, int listIndent)
        {
            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                var blob = await ParseBlobFieldItemAsync(reader, listIndent).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(blob))
                    return blob;
            }

            return null;
        }

        private static async Task<string> ParseBlobFieldItemAsync(LineCursor reader, int itemIndent)
        {
            string hint = null;
            string value = null;

            var line = reader.Current.TrimStart();
            var afterDash = line.Substring(2).TrimStart();
            if (!string.IsNullOrWhiteSpace(afterDash))
            {
                var (key, parsedValue) = SplitKeyValue(afterDash);
                if (key == "Hint")
                {
                    hint = Unquote(parsedValue);
                }
                else if (key == "Value")
                {
                    value = parsedValue == "|"
                        ? await ReadBlockScalarAsync(reader, itemIndent).ConfigureAwait(false)
                        : Unquote(parsedValue);
                }

                if (string.Equals(hint, "Blob", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(value))
                    return value;
            }

            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var next = reader.Current;
                if (next == null || Indent(next) <= itemIndent)
                    break;

                var (key, parsedValue) = SplitKeyValue(next);
                if (key == "Hint")
                {
                    hint = Unquote(parsedValue);
                }
                else if (key == "Value")
                {
                    value = parsedValue == "|"
                        ? await ReadBlockScalarAsync(reader, Indent(next)).ConfigureAwait(false)
                        : Unquote(parsedValue);
                }

                if (string.Equals(hint, "Blob", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(value))
                    return value;

                if (string.Equals(key, "Value", StringComparison.OrdinalIgnoreCase) && parsedValue == "|")
                    continue;

                await reader.AdvanceAsync().ConfigureAwait(false);
            }

            return string.Equals(hint, "Blob", StringComparison.OrdinalIgnoreCase) ? value : null;
        }

        private static async Task<string> FindBlobInLanguagesAsync(LineCursor reader, int listIndent, string language, string version)
        {
            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                var itemIndent = listIndent;
                string currentLanguage = null;
                var languageLine = reader.Current.TrimStart();
                var afterDash = languageLine.Substring(2).TrimStart();
                if (!string.IsNullOrWhiteSpace(afterDash))
                {
                    var (key, value) = SplitKeyValue(afterDash);
                    if (key == "Language")
                        currentLanguage = Unquote(value);
                }

                await reader.AdvanceAsync().ConfigureAwait(false);

                while (!reader.End)
                {
                    await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                    if (reader.End)
                        break;

                    var next = reader.Current;
                    if (next == null || Indent(next) <= itemIndent)
                        break;

                    var (key, value) = SplitKeyValue(next);
                    if (key == "Language")
                    {
                        currentLanguage = Unquote(value);
                        await reader.AdvanceAsync().ConfigureAwait(false);
                        continue;
                    }

                    if (key == "Fields" && IsLanguageMatch(currentLanguage, language) && string.IsNullOrWhiteSpace(version))
                    {
                        await reader.AdvanceAsync().ConfigureAwait(false);
                        var blob = await FindBlobInFieldsAsync(reader, Indent(next)).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(blob))
                            return blob;
                        continue;
                    }

                    if (key == "Versions" && IsLanguageMatch(currentLanguage, language) && !string.IsNullOrWhiteSpace(version))
                    {
                        await reader.AdvanceAsync().ConfigureAwait(false);
                        var blob = await FindBlobInVersionsAsync(reader, Indent(next), version).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(blob))
                            return blob;
                        continue;
                    }

                    await reader.AdvanceAsync().ConfigureAwait(false);
                }
            }

            return null;
        }

        private static async Task<string> FindBlobInVersionsAsync(LineCursor reader, int listIndent, string version)
        {
            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                var blob = await ParseBlobVersionItemAsync(reader, listIndent, version).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(blob))
                    return blob;
            }

            return null;
        }

        private static async Task<string> ParseBlobVersionItemAsync(LineCursor reader, int itemIndent, string version)
        {
            string currentVersion = null;

            var line = reader.Current.TrimStart();
            var afterDash = line.Substring(2).TrimStart();
            if (!string.IsNullOrWhiteSpace(afterDash))
            {
                var (key, value) = SplitKeyValue(afterDash);
                if (key == "Version")
                    currentVersion = Unquote(value);
            }

            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                await reader.SkipBlankAndDocumentMarkersAsync().ConfigureAwait(false);
                if (reader.End)
                    break;

                var next = reader.Current;
                if (next == null || Indent(next) <= itemIndent)
                    break;

                var (key, value) = SplitKeyValue(next);
                if (key == "Version")
                {
                    currentVersion = Unquote(value);
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    continue;
                }

                if (key == "Fields" && IsVersionMatch(currentVersion, version))
                {
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    return await FindBlobInFieldsAsync(reader, Indent(next)).ConfigureAwait(false);
                }

                await reader.AdvanceAsync().ConfigureAwait(false);
            }

            return null;
        }

        private static bool IsLanguageMatch(string candidate, string target)
        {
            return string.IsNullOrWhiteSpace(target) || string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsVersionMatch(string candidate, string target)
        {
            return string.IsNullOrWhiteSpace(target) || string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase);
        }

        private static async Task SkipBlockScalarAsync(LineCursor reader, int scalarIndent)
        {
            await reader.AdvanceAsync().ConfigureAwait(false);

            while (!reader.End)
            {
                var line = reader.Current;
                if (line == null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                {
                    await reader.AdvanceAsync().ConfigureAwait(false);
                    continue;
                }

                var indent = Indent(line);
                if (indent <= scalarIndent)
                    break;

                await reader.AdvanceAsync().ConfigureAwait(false);
            }
        }

        private static int Indent(string line)
        {
            if (string.IsNullOrEmpty(line))
                return 0;

            var count = 0;
            while (count < line.Length && char.IsWhiteSpace(line[count]))
                count++;

            return count;
        }

        private static (string key, string value) SplitKeyValue(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return (string.Empty, string.Empty);

            var start = 0;
            var end = line.Length - 1;

            while (start <= end && char.IsWhiteSpace(line[start]))
                start++;

            while (end >= start && char.IsWhiteSpace(line[end]))
                end--;

            if (start > end)
                return (string.Empty, string.Empty);

            if (line[start] == '-' && start + 1 <= end && line[start + 1] == ' ')
            {
                start += 2;
                while (start <= end && char.IsWhiteSpace(line[start]))
                    start++;
            }

            var separator = line.IndexOf(':', start, end - start + 1);
            if (separator < 0)
                return (line.Substring(start, end - start + 1), string.Empty);

            var keyEnd = separator - 1;
            while (keyEnd >= start && char.IsWhiteSpace(line[keyEnd]))
                keyEnd--;

            var key = keyEnd >= start
                ? line.Substring(start, keyEnd - start + 1)
                : string.Empty;

            var valueStart = separator + 1;
            while (valueStart <= end && char.IsWhiteSpace(line[valueStart]))
                valueStart++;

            var value = valueStart <= end
                ? line.Substring(valueStart, end - valueStart + 1)
                : string.Empty;

            return (key, value);
        }

        private static string Unquote(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var start = 0;
            var end = value.Length - 1;

            while (start <= end && char.IsWhiteSpace(value[start]))
                start++;

            while (end >= start && char.IsWhiteSpace(value[end]))
                end--;

            if (start > end)
                return string.Empty;

            if ((value[start] == '"' && value[end] == '"') ||
                (value[start] == '\'' && value[end] == '\''))
            {
                start++;
                end--;
            }

            return start <= end ? value.Substring(start, end - start + 1) : string.Empty;
        }

        private static Guid ParseGuid(string value)
        {
            if (Guid.TryParse(Unquote(value).Trim('{', '}'), out var id))
                return id;

            return Guid.Empty;
        }

        private static int ParseInt(string value)
        {
            return int.TryParse(Unquote(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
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

        private sealed class LineCursor
        {
            private readonly TextReader reader;

            private LineCursor(TextReader reader)
            {
                this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
            }

            public bool End => Current == null;
            public string Current { get; private set; }

            public static async Task<LineCursor> CreateAsync(TextReader reader)
            {
                var cursor = new LineCursor(reader);
                cursor.Current = await reader.ReadLineAsync().ConfigureAwait(false);
                return cursor;
            }

            public async Task AdvanceAsync()
            {
                if (!End)
                    Current = await reader.ReadLineAsync().ConfigureAwait(false);
            }

            public async Task SkipBlankAndDocumentMarkersAsync()
            {
                while (!End)
                {
                    var line = Current;
                    if (line == null)
                        break;

                    var trimmed = line.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed) || trimmed == "---")
                    {
                        await AdvanceAsync().ConfigureAwait(false);
                        continue;
                    }

                    break;
                }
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
