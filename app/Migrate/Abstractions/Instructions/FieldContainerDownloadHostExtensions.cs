using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public static class FieldContainerDownloadHostExtensions
    {
        private static readonly Guid[] SharedMediaTemplates =
        {
            Guid.Parse("{D56DB3AA-7373-4651-837E-8D3977A0B544}"),
            Guid.Parse("{16692733-9A61-45E6-B0D4-4C0C06F8DD3C}"),
            Guid.Parse("{777F0C76-D712-46EA-9F40-371ACDA18A1C}"),
            Guid.Parse("{7BB0411F-50CD-4C21-AD8F-1FCDE7C3AFFE}"),
            Guid.Parse("{962B53C4-F93B-4DF9-9821-415C867B8903}"),
            Guid.Parse("{9867C0B9-A7BE-4D96-AD7E-4AD18109ED20}"),
            Guid.Parse("{F1828A2C-7E5D-4BBD-98CA-320474871548}"),
            Guid.Parse("{DAF085E8-602E-43A6-8299-038FF171349F}"),
            Guid.Parse("{E76ADBDF-87D1-4FCB-BA71-274F7DBF5670}"),
            Guid.Parse("{B60424A5-CE06-4C2E-9F49-A6D732F55D4B}"),
            Guid.Parse("{0603F166-35B8-469F-8123-E8D87BEDC171}"),
            Guid.Parse("{309EB383-99B6-4722-9FAB-58D8AE802D72}"),
            Guid.Parse("{4F4A3A3B-239F-4988-98E1-DA3779749CBC}")
        };

        private static readonly Guid[] VersionedMediaTemplates =
        {
            Guid.Parse("{E19A2758-F802-4FDC-B497-5FF7B3BAC54B}"),
            Guid.Parse("{3DB3A3CA-A0A9-4228-994B-F70C8E99A1CE}"),
            Guid.Parse("{2A130D0C-A2A9-4443-B418-917F857BF6C9}"),
            Guid.Parse("{F57FB07D-332A-4934-AA67-0A629C5396E2}"),
            Guid.Parse("{611933AC-CE0C-4DDC-9683-F830232DB150}"),
            Guid.Parse("{2E16714D-8406-4445-98B7-CD70F658611B}"),
            Guid.Parse("{C97BA923-8009-4858-BDD5-D8BE5FCCECF7}"),
            Guid.Parse("{EB3FB96C-D56B-4AC9-97F8-F07B24BB9BF7}"),
            Guid.Parse("{374D3A99-C098-4CD2-8FBC-DC2D1CA1C904}"),
            Guid.Parse("{2449F96D-620E-4E8A-A3E0-D354F78BBD73}"),
            Guid.Parse("{CC80011D-8EAE-4BFC-84F1-67ECD0223E9E}"),
            Guid.Parse("{F6F72B6B-F5D5-4ED0-8701-45266461F77B}"),
            Guid.Parse("{1743421C-0D7F-4870-9F7B-70E6F0B63308}")
        };

        public static FieldContainer WithDownloadHost(this FieldContainer container, IPathContext context, string downloadHost, string databaseName)
        {
            var normalized = NormalizeDownloadHost(downloadHost);
            var clone = container?.Clone() ?? new FieldContainer();

            if (string.IsNullOrWhiteSpace(normalized))
                return clone;

            if (!ApplyBlobFieldIfPresent(clone, context, normalized, databaseName))
                QueueBlobDownloadRequests(clone, context, normalized, databaseName);
            return clone;
        }

        public static async Task<FieldContainer> ResolveDownloadHostAsync(this FieldContainer container, IPathContext context, string downloadHost, CancellationToken cancellationToken = default)
        {
            var normalized = NormalizeDownloadHost(downloadHost);
            var clone = container?.Clone() ?? new FieldContainer();

            if (context?.Item == null)
                return clone;

            var requests = context.DequeueBlobDownloadRequests();
            if (requests == null || requests.Count == 0)
                return clone;

            foreach (var request in requests)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var requestHost = NormalizeDownloadHost(request.DownloadHost) ?? normalized;
                if (string.IsNullOrWhiteSpace(requestHost))
                    throw new InvalidOperationException("A download host is required to resolve blob URLs.");

                var blobValue = await context.Item.Repository.GetBlobValueAsync(context.Item.Id, context, request.Language, request.Version, cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(blobValue))
                {
                    var scope = request.IsVersioned
                        ? $"{request.Language}/{request.Version}"
                        : "shared";
                    throw new InvalidOperationException($"Blob data was requested for '{context.Item.Path}' ({scope}) but no blob field value was found.");
                }

                var blobUrl = BuildBlobUrl(context, blobValue, requestHost, request.DatabaseName, request.Language, request.Version);
                if (string.IsNullOrWhiteSpace(blobUrl))
                    continue;

                if (request.IsVersioned)
                {
                    clone.SetVersioned(request.Language, request.Version, "Blob", blobUrl);
                }
                else
                {
                    clone.SetShared("Blob", blobUrl);
                }
            }

            return clone;
        }

        private static bool ApplyBlobFieldIfPresent(FieldContainer container, IPathContext context, string downloadHost, string databaseName)
        {
            if (container == null || context?.Item == null || string.IsNullOrWhiteSpace(downloadHost))
                return false;

            var blobMode = GetBlobMode(context.Item.TemplateId);
            if (blobMode == BlobMode.None)
                return false;

            if (blobMode == BlobMode.Shared)
            {
                if (container.TryGetShared("Blob", out var sharedBlob))
                {
                    var blobUrl = BuildBlobUrl(context, sharedBlob, downloadHost, databaseName);
                    if (!string.IsNullOrWhiteSpace(blobUrl))
                    {
                        container.SetShared("Blob", blobUrl);
                        return true;
                    }
                }

                return false;
            }

            if (container.Versioned == null)
                return false;

            var applied = false;

            foreach (var language in container.Versioned.Keys.ToList())
            {
                foreach (var version in container.Versioned[language].Keys.ToList())
                {
                    if (!container.Versioned[language][version].TryGetValue("Blob", out var blobValue))
                        continue;

                    var blobUrl = BuildBlobUrl(context, blobValue, downloadHost, databaseName, language, version);
                    if (!string.IsNullOrWhiteSpace(blobUrl))
                    {
                        container.Versioned[language][version]["Blob"] = blobUrl;
                        applied = true;
                    }
                }
            }

            return applied;
        }

        private static void QueueBlobDownloadRequests(FieldContainer container, IPathContext context, string downloadHost, string databaseName)
        {
            if (container == null || context?.Item == null)
                return;

            if (!HasPositiveSize(container))
                return;

            var blobMode = GetBlobMode(context.Item.TemplateId);
            if (blobMode == BlobMode.None)
                return;

            if (blobMode == BlobMode.Shared)
            {
                context.QueueBlobDownloadRequest(new BlobDownloadRequest(false, downloadHost, databaseName));
                return;
            }

            if (container.Versioned == null)
                return;

            foreach (var language in container.Versioned.Keys.ToList())
            {
                foreach (var version in container.Versioned[language].Keys.ToList())
                {
                    if (!container.Versioned[language][version].Any())
                        continue;

                    context.QueueBlobDownloadRequest(new BlobDownloadRequest(true, downloadHost, databaseName, language, version));
                }
            }
        }

        private static BlobMode GetBlobMode(Guid templateId)
        {
            if (SharedMediaTemplates.Contains(templateId))
                return BlobMode.Shared;

            if (VersionedMediaTemplates.Contains(templateId))
                return BlobMode.Versioned;

            return BlobMode.None;
        }

        private static string BuildBlobUrl(IPathContext context, string blobValue, string downloadHost, string databaseName, string language = null, string version = null)
        {
            if (context?.Item == null || string.IsNullOrWhiteSpace(downloadHost) || string.IsNullOrWhiteSpace(blobValue))
                return null;

            var bytes = DecodeBlob(blobValue);
            if (bytes == null || bytes.Length == 0)
                return null;

            var md5Hex = ToHex(MD5.Create().ComputeHash(bytes));
            var rel = BuildMediaRelativeUrl(context.Item);
            if (string.IsNullOrWhiteSpace(rel))
                return null;

            var query = BuildBlobQueryString(databaseName, language, version, md5Hex);
            return string.IsNullOrWhiteSpace(query)
                ? $"{downloadHost.TrimEnd('/')}{rel}"
                : $"{downloadHost.TrimEnd('/')}{rel}?{query}";
        }

        private static string NormalizeDownloadHost(string downloadHost)
        {
            if (string.IsNullOrWhiteSpace(downloadHost))
                return null;

            var trimmed = downloadHost.Trim().TrimEnd('/');
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
                return trimmed;

            if (trimmed.Contains("://"))
                return trimmed;

            return $"https://{trimmed.TrimStart('/')}";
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

        private static string BuildMediaRelativeUrl(ISourceItem item)
        {
            var itemId = item?.Id.ToString("N").ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(itemId))
                return null;

            return $"/-/media/{itemId}.ashx";
        }

        private static string BuildBlobQueryString(string database, string language, string version, string md5Hex)
        {
            var parts = new[]
            {
                string.IsNullOrWhiteSpace(database) ? null : $"db={Uri.EscapeDataString(database)}",
                string.IsNullOrWhiteSpace(language) ? null : $"lang={Uri.EscapeDataString(language)}",
                string.IsNullOrWhiteSpace(version) ? null : $"version={Uri.EscapeDataString(version)}",
                string.IsNullOrWhiteSpace(md5Hex) ? null : $"md5={md5Hex}"
            }.Where(part => !string.IsNullOrWhiteSpace(part));

            return string.Join("&", parts);
        }

        private static bool HasPositiveSize(FieldContainer container)
        {
            if (container == null)
                return false;

            var sizeText = container.GetValue("Size");
            return long.TryParse(sizeText, out var size) && size > 0;
        }

        private static string ToHex(byte[] bytes)
        {
            return string.Concat(bytes.Select(b => b.ToString("x2")));
        }

        private enum BlobMode
        {
            None,
            Shared,
            Versioned
        }

    }
}
