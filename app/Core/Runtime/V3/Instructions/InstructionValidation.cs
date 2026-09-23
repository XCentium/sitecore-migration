using Nevnet.Sitecore.Migration.Sdk.Instructions;
using System;
using System.Collections.Generic;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Instructions
{
    internal static class InstructionValidation
    {
        public static void Validate(IInstruction instruction)
        {
            if (instruction == null)
                throw new ArgumentNullException(nameof(instruction));
            if (string.IsNullOrWhiteSpace(instruction.Action))
                throw new ArgumentException("An instruction action is required.", nameof(instruction));

            switch (instruction)
            {
                case CreateItemInstruction create:
                    RequireGuid(create.ItemId, nameof(create.ItemId));
                    RequireText(create.Name, nameof(create.Name));
                    RequireParent(create.Parent, nameof(create.Parent));
                    RequireGuid(create.TemplateId, nameof(create.TemplateId));
                    break;
                case ResetVersionsInstruction reset:
                    RequireGuid(reset.ItemId, nameof(reset.ItemId));
                    break;
                case ChangeTemplateInstruction changeTemplate:
                    RequireGuid(changeTemplate.ItemId, nameof(changeTemplate.ItemId));
                    RequireGuid(changeTemplate.TemplateId, nameof(changeTemplate.TemplateId));
                    break;
                case UpdateFieldsInstruction updateFields:
                    RequireGuid(updateFields.ItemId, nameof(updateFields.ItemId));
                    if (updateFields.Fields == null)
                        throw new ArgumentException("UpdateFields requires a field container.", nameof(instruction));
                    ValidateFields(updateFields.Fields);
                    break;
                case RenameItemInstruction rename:
                    RequireGuid(rename.ItemId, nameof(rename.ItemId));
                    RequireText(rename.Name, nameof(rename.Name));
                    break;
                case MoveItemInstruction move:
                    RequireGuid(move.ItemId, nameof(move.ItemId));
                    RequireParent(move.Parent, nameof(move.Parent));
                    break;
                case DeleteItemInstruction delete:
                    RequireGuid(delete.ItemId, nameof(delete.ItemId));
                    break;
            }
        }

        private static void ValidateFields(FieldContainer fields)
        {
            ValidateFieldMap(fields.Shared, "shared");

            if (fields.Unversioned != null)
            {
                ValidateDistinctAddresses(fields.Unversioned.Keys, "unversioned language");
                foreach (var language in fields.Unversioned)
                {
                    RequireAddress(language.Key, "unversioned language");
                    if (language.Value == null)
                        throw new ArgumentException($"The unversioned field map for language '{language.Key}' cannot be null.", nameof(fields));
                    ValidateFieldMap(language.Value, $"unversioned language '{language.Key}'");
                }
            }

            if (fields.Versioned == null)
                return;

            ValidateDistinctAddresses(fields.Versioned.Keys, "versioned language");
            foreach (var language in fields.Versioned)
            {
                RequireAddress(language.Key, "versioned language");
                if (language.Value == null)
                    throw new ArgumentException($"The version map for language '{language.Key}' cannot be null.", nameof(fields));

                ValidateDistinctAddresses(language.Value.Keys, $"version for language '{language.Key}'");
                foreach (var version in language.Value)
                {
                    RequireAddress(version.Key, $"version for language '{language.Key}'");
                    if (version.Value == null)
                        throw new ArgumentException($"The field map for language '{language.Key}', version '{version.Key}' cannot be null.", nameof(fields));
                    ValidateFieldMap(version.Value, $"language '{language.Key}', version '{version.Key}'");
                }
            }
        }

        private static void ValidateFieldMap(Dictionary<string, string> fields, string location)
        {
            if (fields == null)
                return;

            ValidateDistinctAddresses(fields.Keys, $"field name in {location}");
            foreach (var field in fields)
            {
                RequireAddress(field.Key, $"field name in {location}");
                if (field.Value == null)
                    throw new ArgumentException($"The value for field '{field.Key}' in {location} cannot be null.", nameof(fields));
            }
        }

        private static void ValidateDistinctAddresses(IEnumerable<string> values, string description)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var value in values)
                if (!seen.Add(value))
                    throw new ArgumentException(
                        $"The {description} '{value}' is duplicated using different casing.");
        }

        private static void RequireAddress(string value, string description)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"A non-blank {description} is required.");
        }

        private static void RequireText(string value, string propertyName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"A non-blank {propertyName} is required.");
        }

        private static void RequireGuid(string value, string propertyName)
        {
            if (!Guid.TryParse(value, out var parsed) || parsed == Guid.Empty)
                throw new ArgumentException($"A non-empty GUID is required for {propertyName}.");
        }

        private static void RequireGuid(Guid value, string propertyName)
        {
            if (value == Guid.Empty)
                throw new ArgumentException($"A non-empty GUID is required for {propertyName}.");
        }

        private static void RequireParent(string value, string propertyName)
        {
            if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
                return;
            if (!string.IsNullOrWhiteSpace(value) && value.StartsWith("/sitecore/", StringComparison.OrdinalIgnoreCase))
                return;

            if (!string.IsNullOrWhiteSpace(value))
            {
                var separator = value.IndexOf('/');
                if (separator > 0 && separator < value.Length - 1 &&
                    Guid.TryParse(value.Substring(0, separator), out parsed) && parsed != Guid.Empty &&
                    value.IndexOf("..", StringComparison.Ordinal) < 0)
                    return;
            }

            throw new ArgumentException(
                $"A non-empty GUID, absolute Sitecore path, or GUID-rooted item path is required for {propertyName}.");
        }
    }
}
