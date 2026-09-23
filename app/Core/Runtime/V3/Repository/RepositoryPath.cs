using System;
using System.Text;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Repository
{
    internal static class RepositoryPath
    {
        internal static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        internal static string Normalize(string path, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("An item path is required.", parameterName);

            var value = path.Trim().Replace('\\', '/');
            var normalized = new StringBuilder(value.Length);
            var previousWasSeparator = false;

            foreach (var character in value)
            {
                if (character == '/')
                {
                    if (previousWasSeparator)
                        continue;

                    previousWasSeparator = true;
                }
                else
                {
                    previousWasSeparator = false;
                }

                normalized.Append(character);
            }

            if (normalized.Length == 0 || normalized[0] != '/')
                throw new ArgumentException($"Item path '{path}' must be absolute.", parameterName);

            while (normalized.Length > 1 && normalized[normalized.Length - 1] == '/')
                normalized.Length--;

            return normalized.ToString();
        }
    }
}
