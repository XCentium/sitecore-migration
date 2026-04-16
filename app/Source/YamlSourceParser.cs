using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Source
{
    internal sealed class YamlSourceParser
    {
        public ParsedYamlItem ParseHeader(string filePath)
        {
            using (var stream = File.OpenText(filePath))
            {
                var reader = new LineCursor(stream);
                var item = new ParsedYamlItem { FilePath = filePath };

                while (!reader.End)
                {
                    reader.SkipBlankAndDocumentMarkers();
                    if (reader.End)
                        break;

                    var line = reader.Current;
                    if (line == null)
                        break;

                    if (Indent(line) != 0)
                    {
                        reader.Advance();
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

                    reader.Advance();
                }
            }

            return FinalizeHeader(new ParsedYamlItem { FilePath = filePath }, filePath);
        }

        public ParsedYamlItem Parse(string filePath)
        {
            using (var stream = File.OpenText(filePath))
            {
                var reader = new LineCursor(stream);
                var item = new ParsedYamlItem { FilePath = filePath };

                while (!reader.End)
                {
                    reader.SkipBlankAndDocumentMarkers();
                    if (reader.End)
                        break;

                    var line = reader.Current;
                    if (line == null)
                        break;

                    if (Indent(line) != 0)
                    {
                        reader.Advance();
                        continue;
                    }

                    var (key, value) = SplitKeyValue(line);
                    switch (key)
                    {
                        case "ID":
                            item.Id = ParseGuid(value);
                            reader.Advance();
                            break;
                        case "Parent":
                            item.ParentId = ParseGuid(value);
                            reader.Advance();
                            break;
                        case "Template":
                            item.TemplateId = ParseGuid(value);
                            reader.Advance();
                            break;
                        case "Path":
                            item.Path = Unquote(value);
                            item.Name = GetLeafName(item.Path, filePath);
                            reader.Advance();
                            break;
                        case "SharedFields":
                            reader.Advance();
                            item.SharedFields = ParseFields(reader, 0);
                            break;
                        case "Languages":
                            reader.Advance();
                            item.Languages = ParseLanguages(reader, 0);
                            break;
                        default:
                            reader.Advance();
                            break;
                    }
                }

                return FinalizeHeader(item, filePath);
            }
        }

        private static ParsedYamlItem FinalizeHeader(ParsedYamlItem item, string filePath)
        {
            if (string.IsNullOrWhiteSpace(item.Name))
                item.Name = GetLeafName(item.Path, filePath);

            return item;
        }

        private static List<ParsedYamlField> ParseFields(LineCursor reader, int listIndent)
        {
            var fields = new List<ParsedYamlField>();
            while (!reader.End)
            {
                reader.SkipBlankAndDocumentMarkers();
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                fields.Add(ParseFieldItem(reader, listIndent));
            }

            return fields;
        }

        private static ParsedYamlField ParseFieldItem(LineCursor reader, int itemIndent)
        {
            var field = new ParsedYamlField();
            var line = reader.Current.TrimStart();
            var afterDash = line.Substring(2).TrimStart();
            if (!string.IsNullOrWhiteSpace(afterDash))
            {
                var (key, value) = SplitKeyValue(afterDash);
                ApplyFieldValue(field, key, value, reader, itemIndent);
            }

            reader.Advance();

            while (!reader.End)
            {
                reader.SkipBlankAndDocumentMarkers();
                if (reader.End)
                    break;

                var next = reader.Current;
                if (next == null || Indent(next) <= itemIndent)
                    break;

                var (key, value) = SplitKeyValue(next);
                var consumed = ApplyFieldValue(field, key, value, reader, Indent(next));
                if (!consumed)
                    reader.Advance();
            }

            return field;
        }

        private static bool ApplyFieldValue(ParsedYamlField field, string key, string value, LineCursor reader, int currentIndent)
        {
            switch (key)
            {
                case "ID":
                    field.Id = ParseGuid(value);
                    return false;
                case "Hint":
                    field.Hint = Unquote(value);
                    return false;
                case "Value":
                    field.Value = value == "|" ? ReadBlockScalar(reader, currentIndent) : Unquote(value);
                    return value == "|";
            }

            return false;
        }

        private static List<ParsedYamlLanguage> ParseLanguages(LineCursor reader, int listIndent)
        {
            var languages = new List<ParsedYamlLanguage>();
            while (!reader.End)
            {
                reader.SkipBlankAndDocumentMarkers();
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                languages.Add(ParseLanguageItem(reader, listIndent));
            }

            return languages;
        }

        private static ParsedYamlLanguage ParseLanguageItem(LineCursor reader, int itemIndent)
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

            reader.Advance();

            while (!reader.End)
            {
                reader.SkipBlankAndDocumentMarkers();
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
                    reader.Advance();
                    language.Fields = ParseFields(reader, Indent(next));
                    continue;
                }
                else if (key == "Versions")
                {
                    reader.Advance();
                    language.Versions = ParseVersions(reader, Indent(next));
                    continue;
                }

                reader.Advance();
            }

            return language;
        }

        private static List<ParsedYamlVersion> ParseVersions(LineCursor reader, int listIndent)
        {
            var versions = new List<ParsedYamlVersion>();
            while (!reader.End)
            {
                reader.SkipBlankAndDocumentMarkers();
                if (reader.End)
                    break;

                var line = reader.Current;
                if (line == null || Indent(line) != listIndent || !line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    break;

                versions.Add(ParseVersionItem(reader, listIndent));
            }

            return versions;
        }

        private static ParsedYamlVersion ParseVersionItem(LineCursor reader, int itemIndent)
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

            reader.Advance();

            while (!reader.End)
            {
                reader.SkipBlankAndDocumentMarkers();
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
                    reader.Advance();
                    version.Fields = ParseFields(reader, Indent(next));
                    continue;
                }

                reader.Advance();
            }

            return version;
        }

        private static string ReadBlockScalar(LineCursor reader, int scalarIndent)
        {
            var blockLines = new List<string>();
            reader.Advance();

            while (!reader.End)
            {
                var line = reader.Current;
                if (line == null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                {
                    blockLines.Add(string.Empty);
                    reader.Advance();
                    continue;
                }

                var indent = Indent(line);
                if (indent <= scalarIndent)
                    break;

                blockLines.Add(line.Substring(Math.Min(line.Length, scalarIndent + 2)));
                reader.Advance();
            }

            return string.Join(Environment.NewLine, blockLines).TrimEnd();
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

            public LineCursor(TextReader reader)
            {
                this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
                Current = reader.ReadLine();
            }

            public bool End => Current == null;
            public string Current { get; private set; }

            public void Advance()
            {
                if (!End)
                    Current = reader.ReadLine();
            }

            public void SkipBlankAndDocumentMarkers()
            {
                while (!End)
                {
                    var line = Current;
                    if (line == null)
                        break;

                    var trimmed = line.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed) || trimmed == "---")
                    {
                        Advance();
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
