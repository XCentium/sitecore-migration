using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Instructions
{
    public static class InstructionOutputName
    {
        private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(
            new[]
            {
                "CON", "PRN", "AUX", "NUL",
                "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
            },
            StringComparer.OrdinalIgnoreCase);

        private static readonly char[] WindowsInvalidFileNameCharacters = "<>:\"/\\|?*".ToCharArray();

        public static string GetFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An instruction output name is required.", nameof(name));

            var trimmed = name.Trim();
            if (Path.IsPathRooted(trimmed)
                || trimmed.IndexOf(Path.DirectorySeparatorChar) >= 0
                || trimmed.IndexOf(Path.AltDirectorySeparatorChar) >= 0
                || string.Equals(trimmed, ".", StringComparison.Ordinal)
                || string.Equals(trimmed, "..", StringComparison.Ordinal))
            {
                throw new ArgumentException("Instruction output names cannot contain a path or traversal segment.", nameof(name));
            }

            var invalidCharacters = new HashSet<char>(Path.GetInvalidFileNameChars());
            foreach (var invalidCharacter in WindowsInvalidFileNameCharacters)
                invalidCharacters.Add(invalidCharacter);

            var normalized = new string(trimmed
                .Select(character => character < ' ' || invalidCharacters.Contains(character) ? '_' : character)
                .ToArray())
                .Trim();

            if (string.IsNullOrWhiteSpace(normalized))
                throw new ArgumentException("The instruction output name does not contain a valid file-name character.", nameof(name));

            var deviceName = normalized.Split('.')[0].TrimEnd(' ', '.');
            if (ReservedDeviceNames.Contains(deviceName))
                throw new ArgumentException($"The instruction output name '{name}' is reserved by the operating system.", nameof(name));

            return normalized + ".ndjson";
        }
    }
}
