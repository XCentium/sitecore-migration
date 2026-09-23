using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public static class FieldContainerBlobExtensions
    {
        public static async Task<FieldContainer> ResolveBlobSentinelsAsync(
            this FieldContainer container,
            IItemContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            var clone = container?.Clone() ?? new FieldContainer();
            if (clone.TryGetShared("Blob", out var shared) && string.Equals(shared, FieldContainer.BlobSentinel, StringComparison.Ordinal))
            {
                clone.SetShared("Blob", await ResolveAsync(context, null, null, cancellationToken).ConfigureAwait(false));
            }

            if (clone.Versioned == null)
                return clone;

            foreach (var language in clone.Versioned)
            foreach (var version in language.Value)
            {
                if (version.Value == null || !version.Value.TryGetValue("Blob", out var value) ||
                    !string.Equals(value, FieldContainer.BlobSentinel, StringComparison.Ordinal))
                    continue;

                var sourceLanguage = version.Value.TryGetValue("__SrcLang", out var mappedLanguage) && !string.IsNullOrWhiteSpace(mappedLanguage)
                    ? mappedLanguage
                    : language.Key;
                var sourceVersionText = version.Value.TryGetValue("__SrcVer", out var mappedVersion) && !string.IsNullOrWhiteSpace(mappedVersion)
                    ? mappedVersion
                    : version.Key;
                var sourceVersion = int.TryParse(sourceVersionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : (int?)null;
                version.Value["Blob"] = await ResolveAsync(context, sourceLanguage, sourceVersion, cancellationToken).ConfigureAwait(false);
            }

            return clone;
        }

        private static async Task<string> ResolveAsync(
            IItemContext context,
            string language,
            int? version,
            CancellationToken cancellationToken)
        {
            var blob = await context.GetBlobValueAsync(language, version, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(blob))
                throw new InvalidOperationException($"Blob data was requested for '{context.Item.Path}' but no value was found.");

            var normalized = new string(blob.Where(character => !char.IsWhiteSpace(character)).ToArray());
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(normalized);
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException($"Blob data for '{context.Item.Path}' is not valid base64.", exception);
            }

            using var md5 = MD5.Create();
            var hash = string.Concat(md5.ComputeHash(bytes).Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
            return $"/-/media/{context.Item.Id.ToString("N").ToUpperInvariant()}.ashx?md5={hash}";
        }
    }
}
