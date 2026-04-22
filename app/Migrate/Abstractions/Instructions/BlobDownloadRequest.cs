using System;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public sealed class BlobDownloadRequest
    {
        public BlobDownloadRequest(bool isVersioned, string downloadHost, string databaseName, string language = null, string version = null)
        {
            IsVersioned = isVersioned;
            DownloadHost = downloadHost;
            DatabaseName = databaseName;
            Language = language;
            Version = version;
        }

        public bool IsVersioned { get; }
        public string DownloadHost { get; }
        public string DatabaseName { get; }
        public string Language { get; }
        public string Version { get; }

        public BlobDownloadRequest Clone()
        {
            return new BlobDownloadRequest(IsVersioned, DownloadHost, DatabaseName, Language, Version);
        }
    }
}
