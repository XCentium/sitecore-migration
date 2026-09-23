using System;
using System.IO;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Indexing;
using Nevnet.Sitecore.Migration.Sdk;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Indexing
{
    public sealed class RepositoryIndexStoreTests
    {
        [Fact]
        public async Task InspectReportsAnIncompatibleSchemaWithoutLoadingTheIndex()
        {
            var path = Path.Combine(Path.GetTempPath(), "Nevnet.Sitecore.Migration.Runtime.Tests", Guid.NewGuid().ToString("N") + ".index");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                var store = new RepositoryIndexStore();
                await store.SaveAsync(path, new RepositoryIndexSnapshot
                {
                    SchemaVersion = 1,
                    ProviderName = "test",
                    ProviderFormatVersion = "1",
                    CorpusIdentity = "corpus",
                    RepositoryAlias = "source",
                    CreatedUtc = DateTime.UtcNow,
                    Provenance = "test",
                    ValidationMode = "strict",
                    Records = Array.Empty<ProviderIndexRecord>()
                });

                var bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length >= 2);
                Assert.Equal(0x08, bytes[0]);
                Assert.Equal(0x01, bytes[1]);
                bytes[1] = 0x02;
                File.WriteAllBytes(path, bytes);

                var inspection = await store.InspectAsync(path);
                Assert.Equal(2, inspection.SchemaVersion);
                Assert.Equal(1, inspection.ExpectedSchemaVersion);
                Assert.False(inspection.Compatible);
                await Assert.ThrowsAsync<RepositoryFormatException>(() => store.LoadAsync(path));
            }
            finally
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
        }
    }
}
