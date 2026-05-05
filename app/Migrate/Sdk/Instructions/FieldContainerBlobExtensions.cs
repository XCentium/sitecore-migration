using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public static class FieldContainerBlobExtensions
    {
        public static async Task<FieldContainer> ResolveBlobSentinelsAsync(this FieldContainer container, IPathContext context, CancellationToken cancellationToken = default)
        {
            var clone = container?.Clone() ?? new FieldContainer();
            if (context?.SourceItem == null)
                return clone;

            if (!ContainsBlobSentinel(clone))
                return clone;

            await ResolveSharedBlobAsync(clone, context, cancellationToken).ConfigureAwait(false);
            await ResolveVersionedBlobsAsync(clone, context, cancellationToken).ConfigureAwait(false);

            return clone;
        }

        private static bool ContainsBlobSentinel(FieldContainer container)
        {
            if (container == null)
                return false;

            if (container.TryGetShared("Blob", out var sharedBlob) && string.Equals(sharedBlob, FieldContainer.BlobSentinel, StringComparison.Ordinal))
                return true;

            if (container.Versioned == null)
                return false;

            foreach (var language in container.Versioned)
            {
                foreach (var version in language.Value)
                {
                    if (version.Value != null &&
                        version.Value.TryGetValue("Blob", out var blobValue) &&
                        string.Equals(blobValue, FieldContainer.BlobSentinel, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static async Task ResolveSharedBlobAsync(FieldContainer container, IPathContext context, CancellationToken cancellationToken)
        {
            if (!container.TryGetShared("Blob", out var blobValue) ||
                !string.Equals(blobValue, FieldContainer.BlobSentinel, StringComparison.Ordinal))
            {
                return;
            }

            var resolved = await ResolveBlobValueAsync(context, null, null, "shared", cancellationToken).ConfigureAwait(false);
            container.SetShared("Blob", resolved);
        }

        private static async Task ResolveVersionedBlobsAsync(FieldContainer container, IPathContext context, CancellationToken cancellationToken)
        {
            if (container.Versioned == null)
                return;

            foreach (var language in container.Versioned.Keys.ToList())
            {
                var versions = container.Versioned[language];
                if (versions == null)
                    continue;

                foreach (var version in versions.Keys.ToList())
                {
                    if (!versions.TryGetValue(version, out var fields) || fields == null)
                        continue;

                    if (!fields.TryGetValue("Blob", out var blobValue) ||
                        !string.Equals(blobValue, FieldContainer.BlobSentinel, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var sourceLanguage = fields.TryGetValue("__SrcLang", out var srcLang) && !string.IsNullOrWhiteSpace(srcLang)
                        ? srcLang
                        : language;
                    var sourceVersion = fields.TryGetValue("__SrcVer", out var srcVer) && !string.IsNullOrWhiteSpace(srcVer)
                        ? srcVer
                        : version;

                    var resolved = await ResolveBlobValueAsync(context, sourceLanguage, sourceVersion, $"{sourceLanguage}/{sourceVersion}", cancellationToken).ConfigureAwait(false);
                    fields["Blob"] = resolved;
                }
            }
        }

        private static async Task<string> ResolveBlobValueAsync(IPathContext context, string language, string version, string scope, CancellationToken cancellationToken)
        {
            if (context?.SourceItem == null)
                return null;

            var blobValue = await context.SourceItem.Repository.GetBlobValueAsync(context.SourceItem.Id, context, language, version, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(blobValue))
                throw new InvalidOperationException($"Blob data was requested for '{context.SourceItem.Path}' ({scope}) but no blob field value was found.");

            var blobUrl = BuildBlobUrl(context, blobValue);
            if (string.IsNullOrWhiteSpace(blobUrl))
                throw new InvalidOperationException($"Blob data was requested for '{context.SourceItem.Path}' ({scope}) but could not be converted to a blob URL.");

            return blobUrl;
        }

        private static string BuildBlobUrl(IPathContext context, string blobValue)
        {
            if (context?.SourceItem == null || string.IsNullOrWhiteSpace(blobValue))
                return null;

            var bytes = DecodeBlob(blobValue);
            if (bytes == null || bytes.Length == 0)
                return null;

            var md5Hex = ToHex(MD5.Create().ComputeHash(bytes));
            var rel = BuildMediaRelativeUrl(context.SourceItem);
            if (string.IsNullOrWhiteSpace(rel))
                return null;

            return $"{rel}?md5={md5Hex}";
        }

        private static byte[] DecodeBlob(string blobValue)
        {
            if (string.IsNullOrWhiteSpace(blobValue))
                return null;

            var normalized = new string(blobValue.Where(ch => !char.IsWhiteSpace(ch)).ToArray());
            try
            {
                return Convert.FromBase64String(normalized);
            }
            catch
            {
                return null;
            }
        }

        private static string BuildMediaRelativeUrl(IItem item)
        {
            var itemId = item?.Id.ToString("N").ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(itemId))
                return null;

            return $"/-/media/{itemId}.ashx";
        }

        private static string ToHex(byte[] bytes)
        {
            return string.Concat(bytes.Select(b => b.ToString("x2")));
        }
    }
}
